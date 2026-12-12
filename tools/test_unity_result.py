from pathlib import Path
import tempfile
import unittest
import contextlib
import io
import json
from unittest.mock import patch
from unity_result import inspect, main

class ResultTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.log = self.root/'unity.log'
        self.xml = self.root/'tests.xml'
        self.log.write_text('Test run finished\nExiting batchmode successfully\n', encoding='utf-8')
        self.xml.write_text('<test-run><test-case result="Passed"/></test-run>', encoding='utf-8')

    def test_complete_success(self):
        self.assertTrue(inspect(self.log, 0, self.xml)['ok'])

    def test_shutdown_compiler_error_overrides_green_xml_and_exit(self):
        with self.log.open('a', encoding='utf-8') as stream:
            stream.write("error CS2001: Source file 'Assets/Temporary.cs' could not be found.\nTundra build failed\n")
        self.assertFalse(inspect(self.log, 0, self.xml)['ok'])

    def test_missing_or_empty_report_is_not_a_pass(self):
        self.xml.unlink()
        self.assertFalse(inspect(self.log, 0, self.xml)['ok'])
        self.xml.write_text('<test-run/>', encoding='utf-8')
        self.assertFalse(inspect(self.log, 0, self.xml)['ok'])

    def test_skipped_and_failed_cases_are_not_a_pass(self):
        for state in ('Skipped', 'Failed', 'Inconclusive'):
            self.xml.write_text(f'<test-run><test-case result="{state}"/></test-run>', encoding='utf-8')
            self.assertFalse(inspect(self.log, 0, self.xml)['ok'])

    def test_missing_log_or_nonzero_exit_is_not_a_pass(self):
        self.assertFalse(inspect(self.log, 124, self.xml)['ok'])
        self.log.unlink()
        self.assertFalse(inspect(self.log, 0, self.xml)['ok'])

    def test_missing_odin_contract_rejects_cascades(self):
        self.log.write_text('Packages/com.riseon.firebase/Editor/Requirements/Odin.cs(1): error CS1029: needs Odin\nTundra build failed\n', encoding='utf-8')
        self.assertTrue(inspect(self.log, 1, missing_odin=True)['ok'])
        with self.log.open('a', encoding='utf-8') as stream:
            stream.write('Assets/Generated.cs(2): error CS0246: namespace not found\n')
        self.assertFalse(inspect(self.log, 1, missing_odin=True)['ok'])

    def test_cli_requires_completed_receipt_and_passing_guard(self):
        receipt = self.root/'receipt.json'
        guard = self.root/'guard.json'
        arguments = ['unity_result.py', '--log', str(self.log), '--receipt', str(receipt), '--guard', str(guard), '--tests', str(self.xml)]
        with patch('sys.argv', arguments), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(main(), 2)
            receipt.write_text(json.dumps({'unityPid': 42, 'unityExitCode': 0, 'exitCode': 0}), encoding='utf-8')
            guard.write_text('{"ok":false}', encoding='utf-8')
            self.assertEqual(main(), 1)
            guard.write_text('{"ok":true}', encoding='utf-8')
            self.assertEqual(main(), 0)
            receipt.write_text('{"unityExitCode":0,"exitCode":0}', encoding='utf-8')
            self.assertEqual(main(), 1)

if __name__ == '__main__':
    unittest.main()
