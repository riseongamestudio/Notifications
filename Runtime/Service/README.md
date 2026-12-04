# SDK và lifetime

Dev chờ NotificationSdk.Boot.WhenReady và kiểm outcome trước mutations. Pack chỉ init trong Boot, tự tạo host persistent và sở hữu pause/focus; game không gắn component hay gọi lifecycle hộ. Foreground chỉ lưu desire; background dựng plan, foreground capture open trước cleanup. Minimum session đo thời gian foreground đã chốt khi pause, không tăng trong nền. API chạy trên Unity thread; getter không init. Bootstrapper sở hữu Retry khi init/storage/backend lỗi.

[Về README](../../README.md)
