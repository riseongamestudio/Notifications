# Time semantics

Dev dùng At cho instant, After cho duration từ lúc gọi, Local cho ngày/giờ trong zone hiện tại. Desired lưu instant một lần, không tính lại delay/zone sau restart. Rules resolve từ lần ra nền cuối: duration khác ngày lịch +N, daily slots có count hữu hạn và lead time. DST gap/ambiguity bị từ chối, không dịch giờ; giờ quá hạn không replay. Các occurrence cùng loại hoặc cùng giờ vẫn độc lập có chủ đích.

Dev lưu ý SDK làm mới cache TimeZoneInfo của BCL khi resolve Local và chụp một zone cho mỗi plan mới, để nhận đổi múi giờ hệ thống. At/After và desired đã lưu không đổi theo zone mới. Cache BCL dùng chung toàn process: không giữ lâu reference TimeZoneInfo.Local/Utc để dùng như identity trong ConvertTime; lấy lại property khi cần, theo [hướng dẫn Microsoft](https://learn.microsoft.com/en-us/dotnet/api/system.timezoneinfo.clearcacheddata). Không có polling hay native receiver riêng.

[Về README](../../README.md)
