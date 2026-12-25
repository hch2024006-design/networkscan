# Phát hành Hachihi Network Scanner

## Đổi phiên bản (một chỗ duy nhất)
Sửa `Core\AppInfo.cs` (`Major/Minor/Patch/Build`). Assembly, tiêu đề cửa sổ, chip ở tab giới thiệu, báo cáo,
User-Agent, log và tên file trình cài đặt đều tự lấy từ đó.

## Quy trình build
```
.\build-release.ps1 -Thumbprint <SHA1 chứng chỉ>     # build -> ký exe -> Inno Setup -> ký installer -> SHA256
```
Cần: .NET Framework 4.5+ (csc), Windows SDK (signtool), Inno Setup 6.

## Giảm cảnh báo SmartScreen / antivirus
1. **Ký số** exe *và* trình cài đặt bằng chứng chỉ Code Signing của tổ chức (OV hoặc EV; token USB/HSM hoặc Azure Trusted Signing). Luôn dùng timestamp (`sign.ps1` đã bật).
2. **Phát hành bằng trình cài đặt** (`installer\HachihiNetworkScanner.iss`), cùng nhà phát hành + tên sản phẩm + phiên bản ở mọi bản.
3. Giữ nguyên cùng một chứng chỉ giữa các bản: SmartScreen tính danh tiếng theo chứng chỉ/file và tích luỹ dần theo lượt tải.
4. Đăng SHA256 (`dist\SHA256SUMS.txt`) trên trang tải.
5. Không dùng packer/obfuscator. Exe đã có icon, manifest, thông tin phiên bản (các dấu hiệu "file thật").
6. Khi một antivirus báo nhầm: gửi file đã ký lên trang báo false-positive của hãng đó và Microsoft
   (https://www.microsoft.com/wdsi/filesubmission).
7. Tính năng đọc mật khẩu WiFi đã lưu (tab "WiFi đã lưu") và quét cổng hàng loạt là hành vi dễ bị heuristic gắn nhãn;
   cân nhắc tách thành tuỳ chọn/bản riêng nếu khách doanh nghiệp gặp chặn.

## Gửi log
`AppInfo.SupportEmail` hiện là địa chỉ **giả định** — thay bằng email thật. Nếu có máy chủ nhận log, điền `AppInfo.LogUploadUrl`
(nhận POST `application/zip`); để trống thì app tạo zip trên Desktop và mở email soạn sẵn.
