# Native adapters và simulation

Người kiểm phân biệt Device với Simulation. Android/iOS dùng Unity Mobile Notifications 2.5.0; Editor không gọi native permission coroutine. Android IDs âm từ -2, không -1; iOS identifiers có namespace pack. Không dùng native All, delete channel hoặc clear badge. Channel Reminders/Default và icon resource thuộc pack; OS/user sở hữu mute/presentation. iOS cache/count là quan sát best effort. Build native cần đúng active target, icon Read/Write và resource thực; xem bảng device checks trong Tests README.

Tester dùng Editor permission stand-in UI Toolkit: chọn Allow/Don't allow để hoàn tất yêu cầu; nhiều lời gọi đang chờ dùng chung view. Allow giữ đến cuối phiên, Deny có thể thử lại. Reset/đóng host giữ quyền trước yêu cầu và trả Simulation dismissed. Dev sửa Editor sorting order trong settings rồi Apply definitions and code; native OS không nhận Unity sorting order. Stand-in theo Editor skin, không tạo EventSystem, không có prefab tùy biến cho view chỉ xuất hiện trong Editor.

[Về README](../../README.md)