# Lịch sử thay đổi

Người nâng phiên bản đọc các thay đổi theo Keep a Changelog.

## [Unreleased]

## [2.0.1] - 2026-12-09

- Dev đọc heading lịch sử của bản đã phát hành không còn nhãn đề xuất.

## [2.0.0] - 2026-12-08

- Người bảo trì kiểm rename bằng namespace của type Notifications đã compile, thay vì yêu cầu fixture luôn dùng một namespace cố định.


### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [1.1.4] - 2026-12-07

### 1.1.4

- Dev cài dependency tối thiểu đã kiểm cùng pack: `com.riseon.bootstrapper` 3.0.1, `com.riseon.debug` 3.0.0, `com.riseon.utils` 5.1.1, `com.riseon.propositions` 2.1.1, `com.riseon.serializables` 3.0.0.
- Dev build desktop/WebGL không bị validator chặn; Notifications trả NotApplicable và ghi một lỗi khi Boot trên nền tảng không hỗ trợ, không gọi backend native và không đòi catalog trên Player không hỗ trợ.
- Dev rời trang còn thay đổi chọn Apply hoặc Discard authoring; assembly output chưa hợp lệ vẫn hiện Discard/Keep trước khi thử dựng code; Revert chỉ khôi phục snapshot authoring, không hoàn tác script đã refactor hay Unity notification setup.
- Dev dùng code sinh có Odin gate; code của assembly tùy chọn nằm trong `Assets/RiseOn/Notifications/Generated/`, nối vào assembly bằng asmref. Dev giữ authoring assets và `.meta`; nếu có file sinh cũ, dev xoá input `Assets/RiseOn/Notifications/Notifications.RiseOnNotificationsGenerator.additionalfile` và output `<thư mục asmdef>/Notifications.Generated/Notifications.g.cs` rồi bấm Apply để tạo lại trong `Assets/RiseOn/Notifications/Generated/`. Tool không tự di chuyển asset khi mở trang.
- Tester mở nhóm Notifications trong Debug và chọn các lệnh bắt đầu bằng động từ.
- Người bảo trì chạy test đổi tên trong sandbox có caller khác; test khôi phục mọi file caller đã refactor để không làm hỏng fixture của các pack cùng project.

## [1.1.3] - 2026-12-05

### Phụ thuộc

- Dev cài Bootstrapper 2.0.0, Debug 2.0.0, Utils 5.0.0, Serializables 2.3.1 và Propositions 2.1.0 đã phục vụ từ registry RiseOn; API, dữ liệu và hành vi Notifications giữ nguyên.


## [1.1.2] - 2026-12-05

### Tài liệu

- Dev lấy phiên bản Notifications từ manifest mẫu trong hướng dẫn cài đặt; câu giới thiệu không giữ một số phiên bản riêng có thể lệch sau phát hành.

## [1.1.1] - 2026-12-05

### Sửa lỗi
- Người bảo trì chạy Roslyn harness nhận đầy đủ exception trên stderr và exit code 1 khi lỗi, kể cả lỗi khởi tạo framework references; lượt thành công trả 0.
- Người bảo trì dùng static local helpers với context tường minh cho dựng permission view và chờ kết quả; giữ task dùng chung, fade và teardown.
- Dev cài Notifications theo phiên bản 1.1.0 thống nhất trong hướng dẫn và manifest mẫu.

## [1.1.0] - 2026-12-05

### Thay đổi
- Tester chọn Allow/Don't allow trong permission stand-in UI Toolkit của Editor; Boot vẫn ready trước khi chọn, native Android/iOS và NotificationContentSource giữ nguyên.
- Dev chỉnh Editor sorting order trong Permission (mặc định 31600); hộp thoại theo Editor light/dark ngay khi skin đổi, không tạo EventSystem và không có picker prefab cho view chỉ giả lập.
- Người kiểm có test Allow/Deny, yêu cầu đồng thời, teardown/unload scene không tự cấp quyền, điều hướng bàn phím, sorting order tùy chỉnh và timeScale = 0.

### Nâng cấp
- Dev bấm **Apply definitions and code** một lần để cập nhật catalog/hash với Editor sorting order.
- Người viết test Editor/PlayMode phải chọn nút `allow` hoặc `deny` trên UIDocument `notification-permission` trước khi chờ RequestPermission hoàn tất; hành vi tự Allowed trong Editor đã thay đổi. Allow trả Allowed, Don't allow trả Denied; hủy host/reset giữ trạng thái trước yêu cầu và báo Simulation dismissed.
- API public và dữ liệu lời nhắc giữ nguyên. Dev nâng lên 1.1.0 cần cập nhật test Editor theo lựa chọn permission ở trên.

## [1.0.0] - 2026-12-04

### Phát hành

- Dev cài Bootstrapper 1.0.0, Debug 1.0.0, Propositions 2.1.0, Serializables 2.2.0 và Utils 4.1.0 từ registry; không còn dependency file: tạm.

### Added
- Thêm typed notification catalog, Apply/Preview/Refactor/Revert và đổi tên theo symbol.
- Thêm rules Propositions, SDK reminders/preferences lưu bền, Boot và lifecycle chỉ giao OS khi ra nền.
- Thêm sticky Opened FIFO/dedup, native permission/channel/icon adapters, Editor simulation và Debug contribution non-Final.
- Thêm validator, Roslyn NTF100 và bộ kiểm batchmode cô lập.
- Làm mới zone cho mỗi plan lịch mới, giữ nguyên instant của desired đã lưu qua restart/đổi zone.

### Fixed
- Chặn Apply khi assembly game thiếu reference runtime, kể cả reference GUID; giữ nguyên output đã Apply khi validation lỗi.
- Thu hẹp NotificationDefinition về internal, loại truy vấn MethodInfo trong diagnostic runtime và chuyển helper local sang static.
- Hiển thị đủ snapshot trong Play inspection; nhóm minimum session và thụt timing fields trong Schedule.
- Undo/Redo native setup đồng bộ cache của Unity Mobile Notifications với file settings.

### Known limitations
- Dependency Bootstrapper/Debug còn dùng checkout local trong giai đoạn phát triển.
- Crash giữa callback và commit open có thể replay; delivery thiết bị cần nghiệm thu riêng.