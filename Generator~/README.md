# Generator và analyzer

Người bảo trì dùng .NET SDK 8.0.408, Roslyn 4.3.1 tương thích Unity 6000.3. DLL là analyzer plugin trong Analyzer, tắt mọi platform importer và có label RoslynAnalyzer. Runtime không reflection để tìm leaf/Boot/Debug declarations.

```powershell
./tools/build-generator.ps1 -Dotnet dotnet
dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release
```

Người bảo trì kiểm exit code của harness: 0 khi tất cả assertion đạt; 1 khi lỗi, kèm exception và stack trace trên stderr. Lỗi khởi tạo framework references cũng được báo theo cách này.

Người author chỉ Apply definitions and code trong Settings. Editor ghi additionalfile cùng C# materialized trong assembly game; `NotificationCode` là formatter chung được compile vào cả Editor và generator DLL. DLL kiểm output khớp input (NTF001), và có thể emit cùng text trong Roslyn harness không có output path. Materialized C# cần cho Utils CodeRename vì helper không chạy source generators khi dựng lại compilation của assembly game.

NTF100 cảnh báo game tham chiếu Notifications mà gọi API trong Unity.Notifications, Android hoặc iOS trực tiếp. Message dẫn tới NotificationSdk. Owner/adapter/test assemblies của pack được miễn; assembly không tham chiếu pack không bị kiểm. Game có integration có chủ đích dùng `#pragma warning disable NTF100` cục bộ. Analyzer không quét SDK khác và không đổi code.

[Về README](../README.md)