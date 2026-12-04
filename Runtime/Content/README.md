# Content

Dev khai title/body/locale theo từng definition. Literal variants chỉ thuộc type đó; source tùy chỉnh kế thừa NotificationContentSource và resolve đồng bộ từ text/locale đã load. Pack chọn một variant cho mỗi occurrence rồi giữ cùng native mapping. Content override được lưu với desired entry; không override thì lần dựng plan resolve definition hiện tại. Thiếu content là lỗi, không fallback sang text khác hoặc English.

[Về README](../../README.md)
