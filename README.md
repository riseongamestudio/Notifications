# RiseOn Notifications

Dev game dùng pack để khai lịch nhắc cục bộ và lưu deadline theo state. Pack phục hồi lời nhắc qua restart, chỉ giao OS khi app ra nền, rút lịch của mình khi người chơi quay lại. Android và iOS dùng Unity Mobile Notifications 2.5.0; Editor dùng simulation riêng. Tester chọn Allow/Don't allow trong hộp thoại UI Toolkit khi Editor xin quyền. Dev sửa **Editor sorting order** tại mục Permission (mặc định 31600 theo dải giả lập native của dự án); OS giữ thứ tự hiển thị/theme riêng. Hộp thoại Editor theo skin hiện tại, không tạo EventSystem và không có View Prefab vì người chơi không thấy nó trong build thật.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Cách có | Dùng cho |
|---|---|---|
| Unity 6000.3 | Unity Hub | Android/iOS Player và Editor |
| Odin Inspector | Cài từ Asset Store | Authoring và chuẩn gate assembly RiseOn |
| `com.unity.modules.uielements` 1.0.0 | Module Unity theo package.json | Permission stand-in trong Editor |
| `com.unity.mobile.notifications` 2.5.0 | UPM theo package.json | Native scheduling, quyền, channel, icon, reboot |
| `com.riseon.bootstrapper` 4.0.0 | Registry RiseOn theo package.json | Một NotificationSdk.Boot |
| `com.riseon.debug` 3.0.1 | Registry RiseOn theo package.json | Commands non-Final và contract build |
| `com.riseon.propositions` 2.1.1 | Registry RiseOn theo package.json | Điều kiện rule runtime |
| `com.riseon.utils` 6.1.0 | Registry RiseOn theo package.json | Settings controls và CodeRename |
| `com.riseon.serializables` 3.0.1 | Registry RiseOn theo package.json | Authoring Propositions |

Dev cài các dependency từ registry theo package.json. Kiểm compile không thay cho nghiệm thu delivery trên thiết bị.

## Cài đặt

Dev cấu hình registry RiseOn:

```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}]}
```

Dev thêm Notifications vào manifest sau khi cấu hình registry, dùng phiên bản trong mẫu bên dưới:

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.notifications":"2.0.1"}}
```
<!-- /riseon:self-install -->

Dev dùng checkout local: `"com.riseon.notifications": "file:D:/Unity/Projects/Notifications"`. Repo Git của pack là `https://github.com/riseongamestudio/Notifications.git`. Người phát hành làm theo [CONTRIBUTING](https://github.com/riseongamestudio/Notifications/blob/v1.1.2/CONTRIBUTING.md) trước khi dùng registry/version của Notifications.

## Tổng quan

Dev khai loại và nội dung tại **Project Settings > RiseOn > Notifications**, thêm rules nếu cần, rồi Apply definitions and code. Mỗi definition có GUID `.meta`; đổi key/di chuyển asset không đổi preference hoặc lời nhắc đã lưu. Apply definitions and code ghi catalog runtime, generated input và `Notifications.g.cs` vào assembly game đã chọn. File C# có sẵn trên đĩa để Utils CodeRename thấy cả callers trong cùng assembly; formatter dùng chung với Roslyn DLL. Mở trang, import, Play và build chỉ kiểm tra, không tự Apply definitions and code.

Mỗi rule dùng offsets theo duration, calendar ngày +N với slots, hoặc N daily slots có lead time. Condition Propositions trống ở gốc là luôn đúng; leaf của game phải đọc state đã load, thuần và đồng bộ. Pack evaluate một lần/rule/lần dựng plan nền. Rule false không hủy desired reminder cùng loại; game gọi RemoveReminder khi state hết cần nhắc. Pack không có manager, quiet hours, infinite repeat, badge counter hoặc route/Analytics tự động.

## Hướng dẫn nhanh

1. Dev bấm Create settings, thêm type (ví dụ `EnergyFull`), nhập title/body và chọn namespace/assembly game trước Apply definitions and code. Danh sách rỗng không tự tạo campaign.
2. Dev thêm rules/Condition tùy policy. Variants của từng type độc lập; nguồn content tùy chỉnh kế thừa `NotificationContentSource.Resolve()`.
3. Dev gán small icon Android typed asset (alpha silhouette); large icon tùy chọn. Bấm **Apply local notification setup** để tắt Unity iOS launch authorization, bật Android reschedule và dùng inexact. Nút không đổi push capability/remote registration.
4. Dev Apply definitions and code, đợi compile, rồi cấu hình graph trong **RiseOn > Bootstrapper** để state game đã load trước khi rule được evaluate lúc ra nền. `NotificationSdk.Boot` là đường init duy nhất.
5. Dev nối SDK ở nơi state/deadline/eligibility thực sự đổi:

```csharp
var boot = await NotificationSdk.Boot.WhenReady();
if (!boot.AllowsDependents) return;
// Notifications is generated in the selected game namespace.
NotificationResult result = NotificationSdk.SetReminder(
    Notifications.EnergyFull, NotificationWhen.At(fullEnergyAt));
// When energy becomes full or this reminder is no longer useful:
NotificationSdk.RemoveReminder(Notifications.EnergyFull);
```

Dev không gọi lại Set/Remove khi load cùng save: ledger tự restore. Restore cloud save, đổi tài khoản, migration lần đầu hoặc phát hiện eligibility đã đổi ngoài app là thay đổi state thực; cập nhật đúng entry bị ảnh hưởng tại flow ấy. Process kill không có pause giữ desired nhưng không tạo lịch OS chưa từng submit.

Dev làm UI preference bằng `GetEnabled(type)`/`SetEnabled(type, bool)`; loại mới mặc định bật. Tắt hủy pending đúng loại, giữ desired; bật lại không replay giờ đã qua và không xin quyền.

Toggle **Automatically request permission on app open** mặc định bật. Host thực hiện sau Boot, không đợi prompt để ready. Tester trong Editor phải chọn quyền để hoàn tất RequestPermission; nhiều lời gọi đang chờ dùng chung một hộp thoại. Allow được giữ đến hết phiên; Deny cho phép gọi RequestPermission để thử lại. Đóng host/reset/thoát Play giữ quyền trước đó và hoàn tất yêu cầu với trạng thái Simulation dismissed, không tự cấp quyền. Dev tự gate raw gameplay input nếu cần khi hộp thoại mở; UITK dùng hệ thống input mặc định khi không có EventSystem, còn scene trộn uGUI cần module/actions đúng backend do game cấu hình. Dev tắt toggle nếu muốn gọi `RequestPermission()` sau lời giải thích trong UI game. iOS thường chỉ hỏi một lần; Android 13+ có thể hỏi tối đa hai lần sau Deny tùy OS/target; target ≤32 có thể ngừng sau một Deny. Swipe-away không đổi quyền; gọi SDK không bảo đảm hiện prompt. Dev chỉ gọi `OpenSettings()` khi người chơi yêu cầu. Unity iOS launch auto-request luôn phải tắt để chỉ có một owner.

Owner game chuẩn bị state/route trước khi đăng ký event: `+=` có thể gọi ngay, đồng bộ:

```csharp
NotificationSdk.Opened += OnNotificationOpened;
// Dispose the game-owned listener when its owner is destroyed.
NotificationSdk.Opened -= OnNotificationOpened;
```

Pack giữ mọi open Pending theo FIFO khi chưa có listener, kể cả qua restart; warm response tự phát, không cần hỏi SDK hoặc đăng ký lại theo resume. Mỗi lượt phát lấy snapshot các handler, lỗi handler được ghi và không retry tự động. Dấu dedup theo occurrence giữ A→B→A. **Crash sau callback nhưng trước commit Dispatched có thể giao lại sau restart**; side effect quan trọng của game cần idempotency theo `context.Occurrence`. Pack không cung cấp pull/ack API hay khẳng định exactly-once tại biên crash ấy.

Dev đổi key: **Preview renames → Refactor reviewed callers → Apply definitions and code**. Preview renames dùng symbol đã compile, giữ GUID; lỗi/stale dừng trước ghi, không thay text. Revert unapplied authoring chỉ trả authoring về snapshot Apply definitions and code trên máy, không hoàn tác script đã Refactor reviewed callers. Dev kiểm riêng các nhánh `#if`/Player nằm ngoài ngữ cảnh Editor của CodeRename. Bỏ type sẽ hiện usages/bindings; Apply definitions and code chặn callers hoặc rules còn dùng type đã bỏ.

Tester mở nhóm Notifications trong Debug: Show status, Request permission, Open settings, Schedule test notification, Remove reminder, Clear delivered. Test thay desired của loại đã chọn và vẫn phải đưa app ra nền; không có submit tức thì riêng cho test. Final không có commands. Editor inspection phân biệt desired/owned pending/open Pending và nguồn Simulation; inspection không consume open hay evaluate condition thêm.

Dev bật Read/Write cho texture icon theo yêu cầu Unity Notifications; small icon vuông từ 48 × 48, large icon vuông từ 192 × 192. Validator chặn binding không export được; nút Enable icon Read/Write là thao tác explicit, không tự sửa importer khi mở trang.

Dev build desktop/WebGL giữ pipeline build bình thường; Notifications Boot ghi một lỗi và trả `NotApplicable` trước khi tạo host/backend native. Dev không cần catalog Notifications cho Player không hỗ trợ. Dev chỉ dùng tính năng nhắc trên Android/iOS hoặc Editor simulation.

Dev chọn assembly game cho code sinh; Apply definitions and code ghi `Assets/RiseOn/Notifications/Generated/Notifications.g.cs` và asmref có GUID nếu dùng asmdef. Pack chỉ ghi file khi dev bấm Apply definitions and code. Code sinh có gate `ODIN_INSPECTOR`.

Dev rời trang có thay đổi chưa Apply definitions and code chọn **Apply definitions and code** hoặc **Discard authoring edits**. Nếu validation hoặc rename chưa hoàn tất, dev giữ edits để sửa hoặc Discard authoring edits khi có snapshot trên máy. Dev dùng **Revert unapplied authoring** để khôi phục snapshot; thao tác không hoàn tác refactor source hay Unity notification setup.

## Thành phần

| Thành phần | Người đọc / hướng dẫn |
|---|---|
| [Runtime](Runtime/README.md) | Dev game: lifetime, kết quả, ownership và giới hạn OS |
| [Editor](Editor/README.md) | Dev authoring: Apply definitions and code, đổi tên, setup, validation |
| [Tests](Tests/README.md) | Người kiểm: batchmode cô lập và bảng phủ test |
| [Generator~](https://github.com/riseongamestudio/Notifications/blob/v1.1.2/Generator~/README.md) | Người bảo trì: build DLL và diagnostic NTF100 |

## Lịch sử thay đổi

Người nâng phiên bản đọc [CHANGELOG](CHANGELOG.md).

## Profile khởi động

Dev cấu hình bật/tắt, chặn/nền, predecessor, weight, text, action lỗi và ngưỡng chậm trong **Project Settings > RiseOn > Bootstrapper**, theo từng profile. Pack chỉ khai `CreateDefaults()` và dependency bắt buộc; settings nghiệp vụ vẫn thuộc pack này.

Auto mặc định kích hoạt boot một lần từ scene đầu tiên (scene chưa gán dùng Default). Dev muốn kích hoạt chủ động tắt Auto và gọi `BootSdk.Start(BootProfiles.Gameplay)` sau khi Apply profile keys; hàm trả ngay cùng `BootRun` khi gọi lại cùng profile. Dev `await BootSdk.Completed` để chờ bước chặn hoặc gọi `WhenReady()` trên BootStep tương ứng của pack để đọc kết quả bước. Chờ trước kích hoạt hoặc bước bị tắt báo lỗi rõ; profile khác sau kích hoạt bị từ chối. Dev đọc Snapshot/Report để xem cả bước nền.

## Giấy phép

Người phân phối đọc [MIT](LICENSE.md).
