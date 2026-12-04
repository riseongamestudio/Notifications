# Validation boundaries

Người build cần catalog/input/C# cùng hash, GUID/key/namespace/assembly hợp lệ, assembly output nằm dưới Assets và tham chiếu trực tiếp RiseOn.Notifications (theo tên hoặc GUID), finite rule budget, content và native binding export được. Condition preflight dùng SerializedProperty trên Formula/Not/External: null gốc hợp lệ, missing/cycle/type mất là lỗi; không Evaluate hoặc reflection gọi checker internal. Game leaf/custom source tự chịu trách nhiệm dữ liệu riêng. Validator chỉ lo Notifications, không kiểm graph hoặc cấu hình của pack khác.

[Về README](../../README.md)
