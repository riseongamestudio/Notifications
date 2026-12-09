# Catalog và rules

Dev chỉnh dữ liệu qua Project Settings > RiseOn > Notifications. Definition authoring là asset có GUID .meta riêng; catalog Resources giữ bản bake để Player không dùng AssetDatabase. Mỗi rule có identity riêng, type, finite timing và Condition tùy chọn. Game leaf đọc state đã load; null gốc là unconditional, null node con là lỗi. Boot fields chỉ chỉnh ở trang Bootstrapper; Apply definitions and code giữ chúng.

[Về README](../../README.md)
