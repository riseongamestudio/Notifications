# Native adapters và simulation

Người kiểm phân biệt Device với Simulation. Android/iOS dùng Unity Mobile Notifications 2.5.0; Editor không gọi native permission coroutine. Android IDs âm từ -2, không -1; iOS identifiers có namespace pack. Không dùng native All, delete channel hoặc clear badge. Channel Reminders/Default và icon resource thuộc pack; OS/user sở hữu mute/presentation. iOS cache/count là quan sát best effort. Build native cần đúng active target, icon Read/Write và resource thực; xem bảng device checks trong Tests README.

[Về README](../../README.md)
