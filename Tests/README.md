# Kiểm Notifications

Người kiểm dùng bản chép project/package trong thư mục tạm, Unity 6000.3.19f1 `-batchmode`, timeout hữu hạn; không chạy Unity trên source package hoặc project game. Cài Odin có license, define ODIN_INSPECTOR cho Editor/Android/iOS, thêm testables Notifications và Bootstrapper để dùng BootHarness/PrebuildSetup. Module Odin Mathematics cần com.unity.mathematics trong fixture.

Người kiểm tạo một script marker của assembly game rồi gọi `RiseOn.Notifications.Tests.NotificationBatch.Prepare`, đợi compile. Fixture tạo catalog/content và setup local; project test cần chốt settings của Debug theo README Debug trước Play. Chạy `-runTests -testPlatform EditMode -assemblyNames RiseOn.Notifications.Tests` và PlayMode với `-testFilter RiseOn.Notifications.Tests`, mỗi lượt có `-testResults` riêng, không `-quit` cho test runner. `NotificationBatch.CompileTargets`, `BuildAndroid`, `ExportIOS` là entry batch explicit cho bản chép fixture.

| Nhóm | Bằng chứng tự động |
|---|---|
| Storage/restore/state | NotificationSessionTests: persist failure, corruption, upsert/remove, restart không Set lại, expired/prune |
| Lifecycle/ownership | Pause/focus/initial transition/minimum realtime, own cancel/foreign survivor, reserve/partial submit, 64/65 |
| Conditions/content | Null/true/false/exception đúng rule, một lần/rule, đổi state, không lọc desire, calendar +2/daily/DST |
| Preference/permission | New type true, Stored khi deny, cancel đúng loại, toggle off, auto sau ready, pending task chung |
| Sticky open | FIFO qua restart, late/pre-ready, warm async, A→B→A, Snapshot không consume, multicast/reentrant, handler/persist lỗi và crash replay window |
| Editor | Apply definitions and code ổn định/stale/Revert unapplied authoring, symbol rename và stale callers, assembly reference theo tên/GUID và Apply definitions and code lỗi không ghi đè output, Play inspection đọc snapshot, setup ownership cùng Undo/Redo cả file và cache vendor, ledger replace, condition preflight |
| Editor permission | NotificationPermissionTests: chờ lựa chọn, Deny/Allow, task chung, order tùy chỉnh, không tạo EventSystem, timeScale=0, điều hướng Tab/navigation, hủy host/unload scene không cấp quyền và giải phóng panel |
| SDK/Boot | PlayMode qua BootHarness, SDK, host pause/resume ở timeScale=0 và simulation open dedup |
| Roslyn | Generator~/Tests: deterministic types, invalid input, wrapper diagnostics, alias/static/pragma/exemptions |

Người kiểm không đánh dấu test mô phỏng là delivery thiết bị. Fresh install, denial/swipe, OS settings, channel mute, cold/warm taps thực, reboot/Doze/Focus/Summary, clock/TZ khi tắt, force-stop và release stripping cần Android/iOS thật. Crash sau callback trước commit không có exactly-once tuyệt đối. File kết quả nghiệm thu từng lượt nằm ngoài repo theo task triển khai.

[Về README](../README.md)

Người kiểm build native phải chọn active target từ lúc khởi động Unity: dùng `-buildTarget Android -executeMethod RiseOn.Notifications.Tests.NotificationBatch.BuildAndroid` hoặc `-buildTarget iOS -executeMethod RiseOn.Notifications.Tests.NotificationBatch.ExportIOS`. Chỉ truyền BuildPlayerOptions.target khi Editor vẫn ở target khác không biên dịch processor native của Unity Notifications; validator chặn trường hợp này. Cả hai lệnh kèm -batchmode, -projectPath tới bản chép, -quit, -logFile và timeout từ runner. Fixture Android dùng ARM64 IL2CPP, stripping Minimal, minifyRelease; không ký bằng keystore của game.