# Sticky Opened

Owner game chuẩn bị state trước += vì Pending có thể gọi đồng bộ ngay. Pack giữ FIFO qua restart khi chưa có listener; warm response tự giao, Snapshot không consume. Mỗi dispatch lấy snapshot handlers; reentrant add/remove chỉ ảnh hưởng lượt sau. Handler lỗi vẫn được tính đã nhận và giữ exception; Dispatched được persist sau callback. Crash giữa callback/commit có thể replay, nên side effect quan trọng cần idempotency theo occurrence. Retired definition giữ UnknownDefinition mà không route; payload lạ giữ diagnostic/native evidence.

[Về README](../../README.md)
