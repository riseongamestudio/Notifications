# Apply definitions and code và symbol refactoring

Người bảo trì giữ một formatter NotificationCode dùng chung Editor/Roslyn. Hash và output có thứ tự GUID cố định, object references dùng GUID/local file ID thay instance ID; traversal phải nằm trong depth của subtree. Apply definitions and code không chạy khi mở trang/import/build. Generated C# thật trên đĩa giúp CodeRename bind same-assembly callers; rename phải preview trước khi thay symbol. Revert unapplied authoring chỉ khôi phục authoring snapshot, không undo scripts đã Refactor reviewed callers. Output cũ chỉ được gỡ khi còn khớp snapshot đã Apply definitions and code.

[Về README](../../README.md)
