# Authoring và validation

Dev làm việc tại Project Settings > RiseOn > Notifications. Authoring nằm trong `Assets/RiseOn/Notifications/Editor`; mỗi definition có `.meta` riêng. Catalog runtime nằm trong Resources; definition được clone thành subassets, rules remap theo GUID. Boot fields chỉ sửa trong Bootstrapper trên catalog; Apply definitions and code giữ cấu hình Boot đã có.

Dev chọn output namespace/assembly của game. Với assembly mặc định, file sinh là `Assets/RiseOn/Notifications/Generated/Notifications.g.cs`; với asmdef dưới Assets, file vẫn nằm trong `Assets/RiseOn/Notifications/Generated/` và asmref có GUID nối vào assembly được chọn. Apply definitions and code ghi cùng hash vào catalog/input/type, thứ tự GUID cố định, không timestamp, không ghi lại file code/input không đổi. Đừng sửa file sinh. Source formatter được compile vào Editor và Roslyn DLL; generator kiểm file khớp input, không có refactor bằng regex.

Dev Preview renames/Refactor reviewed callers trước Apply definitions and code khi đổi key. CodeRename dùng compile context Editor và chỉ scripts writable trong Assets/embedded packages. Same-assembly callers được resolve từ generated C# trên đĩa. Preview renames stale hoặc symbol/tool lỗi giữ nguyên nhân; Helper ghi definition/code kiểm mọi original trước khi ghi tuần tự, không hứa rollback I/O. Bỏ type preview cả script/rule/asset bindings; asset gốc được giữ cho Undo/Revert unapplied authoring. Dev tự bỏ/reassign usages còn lại trước Apply definitions and code.

Người build bị chặn bởi catalog/generated stale, key/GUID sai hoặc trùng, rule/count/content/config/platform sai, thiếu icon/setup. Preflight condition dùng SerializedProperty để kiểm standard Formula/Not/External và cycle/missing reference; không gọi evaluator, không reflection checker private, không kiểm nghiệp vụ leaf. Custom leaf/source phải tự validate data và đọc state đã load.

Nút Apply local notification setup là thao tác riêng: iOS launch authorization off, Android reboot reschedule on, exact flags off. Icon field đọc binding Unity thật và ghi qua API Unity khi dev sửa, không có string ID mirror. Tool giữ một Undo record cho native settings; không sửa push configuration. Preview ngoài Play chỉ resolve thời gian và ghi Condition not evaluated. Play inspection không nhận event thay game.

[Về README](../README.md)

Dev bật Read/Write cho texture icon theo yêu cầu Unity Notifications; small icon vuông từ 48 × 48, large icon vuông từ 192 × 192. Validator chặn binding không export được; nút Enable icon Read/Write là thao tác explicit, không tự sửa importer khi mở trang.


Dev đổi assembly nhận output qua Apply definitions and code: tool chỉ gỡ file output cũ khi nội dung còn khớp hoàn toàn snapshot input cũ. File đã sửa/mất thì dừng và yêu cầu phục hồi; không để hai generated classes tồn tại ở hai assemblies. Đổi namespace không phải member-key refactor; dev chuyển các namespace references bằng công cụ IDE trước khi chốt cấu hình mới.


Người đọc theo chủ đề: [Authoring](Authoring/README.md), [Settings](Settings/README.md), [Setup](Setup/README.md), [Validation](Validation/README.md).

Dev dùng runtime catalog tại `Assets/RiseOn/Notifications/Resources/RiseOnNotificationCatalog.asset`; authoring settings và definition assets ở `Assets/RiseOn/Notifications/Editor/` để không đóng gói dữ liệu chỉ dành Editor vào Player. Dev giữ code sinh và input trong `Assets/RiseOn/Notifications/Generated/`; assembly game tùy chọn nhận code qua asmref có GUID.