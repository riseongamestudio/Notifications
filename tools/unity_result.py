"""A completed process, its full log and its test report form one gate result."""
from pathlib import Path
import argparse
import json
import re
import sys
import xml.etree.ElementTree as ET

def inspect(log, exit_code, xml=None, missing_odin=False):
    log = Path(log)
    errors = []
    failures = []
    if not log.is_file():
        return {'ok': False, 'failures': ['Unity log missing'], 'compilerErrors': []}
    with log.open(encoding='utf-8', errors='replace') as stream:
        for line in stream:
            if re.search(r'\berror CS\d+\b', line):
                errors.append(line.strip())
            if re.search(r'Timeout while updating|Update finished with error', line) or (not missing_odin and 'Tundra build failed' in line):
                failures.append(line.strip())
    if missing_odin:
        if exit_code != 1 or not errors or any('CS1029' not in error or 'Requirements/' not in error.replace('\\', '/') for error in errors):
            failures.append('Expected exit 1 and only missing-Odin Requirements diagnostics')
    else:
        if exit_code != 0:
            failures.append(f'Unity exit {exit_code}')
        if errors:
            failures.append('Compiler diagnostics occurred, including after the test report')
    result = {'ok': not failures, 'failures': failures, 'compilerErrors': sorted(set(errors))}
    if xml is not None:
        xml = Path(xml)
        if not xml.is_file() or xml.stat().st_size > 50_000_000:
            failures.append('Test report missing or exceeds size limit')
        else:
            report = ET.parse(xml).getroot()
            cases = list(report.iter('test-case'))
            result['tests'] = {'total': len(cases), 'passed': sum(case.get('result') == 'Passed' for case in cases)}
            if not cases or any(case.get('result') != 'Passed' for case in cases):
                failures.append('Every selected test must run and pass without skips')
    result['ok'] = not failures
    return result

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--log', required=True, type=Path)
    parser.add_argument('--receipt', required=True, type=Path)
    parser.add_argument('--guard', required=True, type=Path)
    parser.add_argument('--tests', type=Path)
    parser.add_argument('--missing-odin', action='store_true')
    args = parser.parse_args()
    try:
        for path in (args.receipt, args.guard):
            if path.stat().st_size > 50_000_000:
                raise ValueError('Receipt exceeds size limit')
        receipt = json.loads(args.receipt.read_text(encoding='utf-8'))
        guard = json.loads(args.guard.read_text(encoding='utf-8'))
        result = inspect(args.log, receipt.get('unityExitCode'), args.tests, args.missing_odin)
        if not receipt.get('unityPid') or receipt.get('exitCode') != (1 if args.missing_odin else 0):
            result['failures'].append('Unity invocation did not complete with the expected process result')
        if guard.get('ok') is not True:
            result['failures'].append('Account-state guard did not pass')
        result['ok'] = not result['failures']
        print(json.dumps(result, ensure_ascii=True, indent=2))
        return 0 if result['ok'] else 1
    except Exception as error:
        print(json.dumps({'ok': False, 'error': type(error).__name__ + ': ' + str(error)}))
        return 2

if __name__ == '__main__':
    sys.exit(main())
