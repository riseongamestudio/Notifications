# Runtime Notifications

Dev game dùng `NotificationSdk` sau khi Boot outcome cho phép tiếp tục; mutations chỉ trên Unity thread. Getter không init. `SetReminder` lưu một entry/type trước khi trả Stored, gồm instant đã resolve và expiry. `At` giữ instant, `After` resolve lúc gọi, `Local(date,time)` dùng zone lúc gọi. Restart không reset delay hoặc đổi zone của desire. DST ambiguous/invalid bị từ chối; không clamp giờ quá hạn.

Pack tự nhận pause: active→background ghi anchor, evaluate rules rồi dựng finite plan cùng desire. Focus loss riêng không schedule; resume/focus capture open trước cleanup. Foreground rút own pending/delivered, giữ desire/inbox/preferences/dedup. Thời lượng phiên dùng realtime unscaled; mặc định minimum 0. State thay đổi lúc đã ở nền cập nhật cùng pipeline.

Dev đọc `Snapshot` (null trước init) để xem readiness, permission/capabilities cùng observed time, preferences, desired, owned IDs, conditions, outcomes và Pending opens. Stored chỉ xác nhận persist mong muốn. Requested chỉ xác nhận gọi Unity API; không chứng minh OS accepted/delivered. Simulated không phải permission/delivery thật. Unknown/error không thành Allowed; denied/channel mute không tự tắt preference. iOS cache và pending count là best effort, không phải OS transaction.

Android adapter dùng IDs âm từ -2, không -1; mapping reserve được persist trước submit. iOS identifiers có namespace pack. ClearDelivered và ClearAllDelivered chỉ đi qua own mapping, không native All; không xóa channel, không reset badge. iOS Body được điền, Badge=-1, request chỉ Alert+Sound với remote registration=false. Android dùng channel Default, inexact và không foreground alert.

Người kiểm lỗi xem kết quả Failed/InvalidPlan/InvalidContent/CapacityExceeded cùng exception gốc. Validate plan trước native mutation; partial native/persistence failure giữ record còn cần cleanup, không rollback giả. Lỗi một condition ghi ConditionFailed đúng rule và exception; rule khác/desire vẫn có thể được gửi. Rule không lọc desire cùng type.

Pack giới hạn plan cùng foreign pending đang quan sát ở 64; không trim và không hủy foreign IDs. Không có refill nền, exact scheduling, quiet hours, delivery callback, receiver riêng hoặc deadline veto sau OS đã trì hoãn. Clock/TZ đổi khi app tắt giữ semantics backend; resume bỏ plan cũ, lần ra nền sau resolve calendar lại. Android reboot dùng receiver Unity. Người tích hợp tự kiểm minify/IL2CPP, native rendering, Doze/OEM/Focus/Summary và coexistence trên thiết bị.

Opened giữ Pending trước cleanup, dispatch FIFO khi ready+có listener, persist Dispatched sau callback. Handler exception vẫn tính đã nhận; mọi handler trong snapshot được gọi, lỗi giữ occurrence/stack. Persist sau callback lỗi chặn replay trong phiên nhưng đĩa vẫn Pending: crash có thể replay. Pack giữ dấu dedup tối thiểu vì recent intent có thể lặp, không cắt TTL/count tùy ý.

[Về README](../README.md)

Dev xóa một definition khỏi catalog đã Apply definitions and code sẽ nghỉ lời nhắc desired của GUID ấy ở lần restore/prune tiếp theo; Snapshot ghi Removed sau khi persist. Preference, native ownership mapping và dedup vẫn giữ cho cleanup/open. Open Pending của definition đã bị bỏ được giữ với UnknownDefinition và không route. Payload malformed/unsupported/unknown nhận diagnostic, giữ bằng chứng native và không chặn readiness; lỗi query hoặc persist thật vẫn theo Boot/lifecycle failure contract.


Người đọc theo chủ đề: [Types](Types/README.md), [Content](Content/README.md), [Settings](Settings/README.md), [Schedule](Schedule/README.md), [Service](Service/README.md), [State](State/README.md), [Open](Open/README.md), [Platforms](Platforms/README.md), [Debug](Debug/README.md).
