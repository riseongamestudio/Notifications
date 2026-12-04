# Ledger và outcomes

Người bảo trì giữ version header, atomic file replacement và persist trước Stored. Desired, preferences, owned native mapping và Pending/Dispatched là các consumer riêng: cleanup không xóa desire/inbox, opt-out không sửa OS permission. Ledger và OS không chung transaction; reserve trước submit để cancel được khi crash, partial failure phải hiện rõ. Chỉ Requested/ObservedPending khi thực sự quan sát được, không Delivered. File hỏng không reset thành first install; không cắt dedup tùy count/TTL.

[Về README](../../README.md)
