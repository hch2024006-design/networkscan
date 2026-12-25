# Bàn giao: Slack gửi file CSV + So sánh các lần quét

Áp dụng cho `HachihiNetworkScanner_v7_patched_1.zip` (thư mục `HachihiNetworkScanner_v5`). Hai đặc tả: *Bổ sung Slack Bot Token để gửi kèm file CSV* và *Thiết kế lại chức năng So sánh lịch sử quét mạng*.

## 1. Danh sách file thay đổi (so với gói zip gốc)

**File mới (6)** – logic đã tách khỏi giao diện:

| File | Vai trò |
|---|---|
| `UI/SlackBot.cs` | Slack External Upload (`files.getUploadURLExternal` → POST file → `files.completeUploadExternal`), lưu Bot Token bằng Windows DPAPI (qua `Core/SecretStore.cs`), kiểm tra cấu hình, dịch mã lỗi Slack sang tiếng Việt; `upload_url` chỉ chấp nhận `https` tới `slack.com`/`*.slack.com` |
| `Core/AdminCsv.cs` | Dựng CSV (UTF-8 BOM) từ **dữ liệu snapshot báo cáo đang có**: `network_devices`, `open_ports`, `security_findings` (rủi ro lấy từ chính `RiskAnalyzer` của Tổng quan/Báo cáo). Không gửi file rỗng, tên file có thời điểm `yyyyMMdd_HHmm`, chặn công thức Excel |
| `Core/SecretStore.cs` | Mã hoá/giải mã DPAPI bằng P/Invoke `crypt32.dll` → **không cần** tham chiếu `System.Security.dll`, build script không phải sửa |
| `Engine/SnapshotComparer.cs` | Logic so sánh hai lần quét (thuần dữ liệu, không UI, không quét mạng, không sửa lịch sử) |
| `UI/CompareHtml.cs` | Báo cáo HTML tự chứa cho kết quả so sánh (không tải gì từ mạng, nội dung được mã hoá HTML, có nút "In / Lưu PDF"). Gọi từ menu "Xuất báo cáo ▾ → Báo cáo HTML" của màn so sánh. Ảnh mẫu: `docs/anh_giao_dien/bao_cao_so_sanh_html.png` |
| `UI/ComparePanel.cs` | Màn hình "So sánh các lần quét" (khu vực A/B/C, bộ lọc, chi tiết, xuất CSV) |

**File sửa (9)** – đều là sửa nhỏ:

| File | Nội dung sửa |
|---|---|
| `UI/AlertService.cs` | `PortLabel`/`NotablePorts` đổi `private`→`internal`; `SendAdminSummaryAsync` gọi hàm mới `SendWebhookAndSlackFiles` (gửi văn bản bằng Webhook **như cũ**, rồi gửi CSV nếu có Bot Token + Channel ID, ghi log `[SLACK]`); `Redact` thêm che token `xoxb-…`; báo cáo có thêm dòng "- Slack gửi tệp CSV: đã cấu hình / chưa cấu hình (không bắt buộc)". **Không đụng** code Telegram, `Raise`/cảnh báo tức thời |
| `UI/SettingsForm.cs` | Thêm nhóm "Cấu hình gửi file đính kèm Slack"; form có thanh cuộn để vừa màn hình nhỏ; `Save()` trả `bool` |
| `UI/MainForm.cs` | `InitializeComparePanel()` (thay nội dung tab lịch sử bằng `ComparePanel`); `RefreshHistoryGrid()` thêm cập nhật panel. Cách lưu lịch sử **không đổi** |
| `UI/MainForm.Designer.cs` | Đổi nhãn tab thành "So sánh lần quét" |
| `UI/AboutView.cs` | Đổi tên tính năng ở trang Giới thiệu |
| `Engine/HistoryManager.cs` | Thêm `LastLoadError`; khi file lịch sử hỏng thì sao lưu `.bak` trước khi bị ghi đè. Định dạng lưu **không đổi** |
| `HachihiNetworkScanner.csproj` | Thêm 6 file mới (không thêm tham chiếu nào). `build.ps1`, `build-release.ps1`, `dich.bat` **không đổi** (dùng `/recurse:*.cs`) |
| `tests/RunTests.cs`, `tests/run-tests.bat` | Thêm nhóm kiểm thử so sánh (tiêu chí 3–12) |

**Thêm vào `tests/`:** `SlackMockTest.cs`, `run-slack-tests.bat` (máy chủ Slack giả lập, tiêu chí Slack 1–7). `docs/anh_giao_dien/` chứa ảnh giao diện sau chỉnh sửa.

## 2. Hướng dẫn tạo Slack Bot và cấp quyền `files:write`

1. Vào https://api.slack.com/apps → **Create New App** → *From scratch* → đặt tên (ví dụ `Hachihi Scanner`) và chọn workspace.
2. **OAuth & Permissions** → *Bot Token Scopes* → thêm **`files:write`** (bắt buộc).
   Tuỳ chọn: `channels:read` (channel công khai) hoặc `groups:read` (channel riêng) để nút *Kiểm tra cấu hình* xác nhận được bot đã vào channel. Không có thì vẫn dùng được, lỗi channel sẽ báo khi gửi file.
3. **Install to Workspace** (nếu sau này thêm scope phải *Reinstall*) → sao chép **Bot User OAuth Token** (dạng `xoxb-…`).
4. Trong channel Slack nhận file, gõ `/invite @tên-bot`.
5. Lấy Channel ID: chuột phải channel → *View channel details* → cuối cửa sổ có **Channel ID** (dạng `C0123456789`). Không dùng tên `#channel`.

## 3. Cấu hình trong ứng dụng

1. **Cài đặt → WEBHOOK**: dán Webhook URL (Incoming Webhooks) và tick *Gửi cảnh báo tới Webhook URL*.
2. **Cài đặt → CẤU HÌNH GỬI FILE ĐÍNH KÈM SLACK**: nhập Slack Bot Token (che ký tự, nút *Hiện/Ẩn*) và Slack Channel ID.
3. Bấm **Kiểm tra cấu hình** (kiểm tra token, quyền `files:write`, bot có trong channel) rồi **Lưu cấu hình**. Trạng thái hiển thị: *Đã cấu hình / Chưa đủ / Chưa cấu hình*.
4. Gửi báo cáo bằng nút **Gửi báo cáo quản trị** như hiện tại. Báo cáo **không** tự gửi sau mỗi lần quét.
5. **Xóa cấu hình** xóa hẳn token và channel đã lưu. Ô token luôn để trống khi mở lại (token đã lưu không bao giờ hiện lên màn hình); để trống ô token khi lưu = giữ token cũ.

**Quy tắc gửi:** chỉ Webhook → gửi văn bản, không gửi file, không báo thiếu Bot Token. Webhook + Bot Token + Channel ID → gửi văn bản trước, rồi các file CSV của đúng snapshot đó. File CSV chỉ gửi khi Webhook đang bật (đúng trường hợp B của đặc tả).

**Lưu token:** `settings.ini` chỉ chứa chuỗi DPAPI mã hoá (`alert.slack.token.enc`), gắn với tài khoản Windows hiện tại; chép sang máy/tài khoản khác sẽ không giải mã được (phải nhập lại). Nếu không mã hoá được thì không lưu, tuyệt đối không ghi văn bản thuần.

**Log mẫu (đã chạy thật với máy chủ giả lập):**
```
[SLACK] Bắt đầu gửi báo cáo quản trị.
[SLACK] Gửi báo cáo văn bản: SUCCESS.
[SLACK] Upload network_devices_20261207_143005.csv: SUCCESS.
[SLACK] Upload open_ports_20261207_143005.csv: FAILED - missing_scope.
[SLACK] Upload security_findings_20261207_143005.csv: FAILED - missing_scope (bỏ qua vì lỗi chung ở file trước).
[SLACK] Hoàn tất: 1 báo cáo văn bản thành công, 1 file thành công, 2 file thất bại.
```
Lỗi chung (token, quyền, channel) làm dừng các file còn lại để không gọi Slack vô ích; vẫn đếm là thất bại và ghi rõ.

## 4. Logic so sánh các lần quét

**Nhận diện cùng một thiết bị** (thứ tự ưu tiên, không ghép khi không chắc chắn):
1. MAC hợp lệ và duy nhất ở cả hai lần quét (chuẩn hoá `AA-BB…`/`aa:bb…`; bỏ `00:…:00`, `FF:…:FF`).
2. Không có MAC: tên máy duy nhất, không mâu thuẫn MAC, và phải có thêm bằng chứng trùng khớp (ví dụ cùng IP/hãng/cổng).
3. IP chỉ dùng khi không mâu thuẫn MAC/tên và có bằng chứng khác IP trùng khớp; nếu có nhiều ứng viên thì không ghép.

Không đủ căn cứ → nhóm **"Chưa xác định"** (không tự kết luận mới/mất). Hai thiết bị cùng IP nhưng khác MAC không bao giờ được ghép. IP đổi mà MAC trùng vẫn là cùng thiết bị (nhóm "Có thay đổi").

**Phân loại:** Thiết bị mới / Không còn phát hiện (không dùng "đã xóa", "đã mất") / Có thay đổi / Không thay đổi / Chưa xác định. Các trường so sánh: tên, IP, MAC, hãng, hệ điều hành, trạng thái online, danh sách cổng mở — chỉ khi cả hai lần quét có dữ liệu đáng tin ("Chưa kết nối cổng" không bị coi là "không có cổng").

**Trạng thái đặc biệt:** chưa có lịch sử / chỉ một lần quét (hướng dẫn), cùng bản ghi hoặc cùng thời điểm+dải (chặn), lần quét rỗng/thiếu dữ liệu (cảnh báo), khác dải mạng (cảnh báo + hỏi xác nhận), lỗi đọc lịch sử (thông báo dễ hiểu), không thay đổi (kết luận riêng).

**Hiệu năng:** tra cứu theo từ điển khóa; so sánh chạy ở luồng nền có trạng thái "Đang so sánh"; lưới ở chế độ ảo. 5.000 thiết bị so sánh trong khoảng 45 ms.

**Xuất CSV:** nút *Xuất CSV* có xuất toàn bộ / từng nhóm / tổng quan; dữ liệu lấy từ chính kết quả đang hiển thị, UTF-8 BOM.

## 5. Kết quả kiểm thử

Môi trường kiểm thử: Mono 6.8 trên Linux (không có Windows). Giao diện được dựng thật bằng Xvfb và chụp ảnh; mô phỏng Slack bằng máy chủ HTTP giả lập. **Chưa chạy trên Windows với Slack thật** (xem mục 6).

### Slack (11 tiêu chí)
| # | Tiêu chí | Kết quả | Cách kiểm |
|---|---|---|---|
| 1 | Chỉ Webhook | Đạt: gửi văn bản, không gọi Slack API, không lỗi | Máy chủ giả lập |
| 2 | Webhook + Token + Channel | Đạt: 3 file upload & hoàn tất đúng channel, có BOM, tên có thời gian, văn bản gửi trước | Máy chủ giả lập |
| 3 | Token sai | Đạt: báo lỗi xác thực, không crash, văn bản vẫn gửi | Máy chủ giả lập |
| 4 | Thiếu `files:write` | Đạt: báo lỗi quyền, văn bản vẫn gửi; *Kiểm tra cấu hình* cũng báo thiếu quyền | Máy chủ giả lập |
| 5 | Channel sai / bot chưa vào | Đạt: báo lỗi rõ; không báo thành công khi Slack chưa xác nhận | Máy chủ giả lập |
| 6 | Không có CSV | Đạt: chỉ gửi văn bản | Máy chủ giả lập |
| 7 | CSV rỗng | Đạt: không upload file rỗng | Máy chủ giả lập |
| 8 | Telegram nguyên trạng | Đạt theo diff: không có dòng Telegram nào bị sửa | Đối chiếu diff |
| 9 | Cảnh báo tức thời nguyên trạng | Đạt theo diff: `Raise`/`SendRemoteAsync` không đổi | Đối chiếu diff |
| 10 | Không tự gửi sau khi quét | Đạt: nơi duy nhất gọi `SendAdminSummaryAsync` là nút trong Cài đặt | Rà soát mã |
| 11 | Bấm gửi → gửi dữ liệu hiện có + CSV tương ứng | Đạt: văn bản và CSV dựng từ cùng một `AdminSnapshot` | Máy chủ giả lập |

Kiểm tra bổ sung: `settings.ini` không chứa token thuần; log không chứa `xoxb-`; *Xóa cấu hình* xóa token; ô CSV bắt đầu bằng `=` được chặn công thức. Tổng 26/26 kiểm tra đạt (gồm kiểm tra `upload_url` lạ bị từ chối) (`tests/run-slack-tests.bat`).

### So sánh các lần quét (14 tiêu chí)
| # | Tiêu chí | Kết quả | Cách kiểm |
|---|---|---|---|
| 1 | Tự chọn hai lần quét gần nhất | Đạt | Chạy giao diện, ảnh chụp |
| 2 | Đổi mốc → tính lại | Đạt theo mã: đổi mốc xóa kết quả cũ, bấm *So sánh ngay* tính lại | Rà soát mã (chưa thao tác tay) |
| 3 | Thiết bị mới | Đạt | Test tự động |
| 4 | Không còn phát hiện | Đạt | Test tự động |
| 5 | Đổi IP, MAC giữ nguyên | Đạt: cùng thiết bị, ghi IP cũ/mới | Test tự động |
| 6 | Cùng IP khác MAC | Đạt: không ghép | Test tự động |
| 7 | Đổi tên | Đạt: hiện tên cũ/mới | Test tự động |
| 8 | Đổi cổng mở | Đạt: hiện cổng cũ/mới | Test tự động |
| 9 | Thiếu định danh | Đạt: nhóm "Chưa xác định" | Test tự động |
| 10 | Không có thay đổi | Đạt: kết luận riêng | Test tự động |
| 11 | Khác dải quét | Đạt: cảnh báo + hỏi xác nhận | Test tự động / mã |
| 12 | Danh sách lớn | Đạt: 5.000 thiết bị ≈ 45 ms, tính ở luồng nền | Test tự động |
| 13 | Xuất CSV | Đạt: số dòng = số mục so sánh; nhóm "Mới" chỉ xuất nhóm đó | Chạy thử `BuildCsv` |
| 14 | Chuyển chức năng khác | Chưa thao tác tay; ứng dụng khởi động đủ, log không có lỗi, `ComparePanel` chỉ đọc `_history` | Chạy toàn bộ ứng dụng trong Xvfb |

Bộ kiểm thử có sẵn của dự án (`tests/run-tests.bat`) vẫn đạt, nay 116/116 (thêm nhóm so sánh, so sánh trường hợp biên và CSV). Build theo cách `build.ps1` dùng (`/recurse:*.cs`) biên dịch sạch.

## 6. Cần kiểm tra trên Windows trước khi phát hành
- Chạy `tests\run-tests.bat` và `tests\run-slack-tests.bat` (dùng DPAPI thật; trên Linux/Mono đặt `HACHIHI_FAKE_DPAPI=1` để dùng bộ mã hoá giả khi chạy thử).
- Gửi thử với một Slack workspace thật: Webhook + Bot Token + Channel ID, thử cả token sai/thiếu quyền.
- Xem tab "So sánh lần quét" và hộp thoại Cài đặt ở cỡ cửa sổ nhỏ/lớn và DPI cao (ảnh trong `docs/anh_giao_dien/` chụp bằng font thay thế, không phải Segoe UI).
- Ảnh "trước chỉnh sửa" không kèm theo (môi trường kiểm thử không chạy được giao diện cũ trực tiếp trên Windows); ảnh "sau" nằm trong `docs/anh_giao_dien/`.

## 7. Xác nhận không ảnh hưởng chức năng hiện có
- Quét mạng, `LanScanEngine`, cách lưu lịch sử (`history_snapshots.xml`), xuất báo cáo/CSV/XLSX hiện có: **không sửa**.
- Màn so sánh cũ: các điều khiển cũ vẫn còn trong mã nhưng không hiển thị; `HistoryManager.CompareSnapshots` giữ nguyên.
- Telegram và cảnh báo tức thời: **không sửa**.

## 8. Ghi chú về bản hợp nhất và giới hạn đã biết
- Bản này hợp nhất hai hướng làm: giữ màn so sánh, xử lý lỗi Slack, ẩn token trên giao diện và bộ test mô phỏng Slack; lấy từ bản của kỹ sư tập sự phần `AdminCsv` (dùng `RiskAnalyzer`), `SecretStore`, kiểm tra miền `upload_url`, dòng trạng thái trong báo cáo và test CSV.
- Không đưa vào các thay đổi ngoài phạm vi (báo cáo PDF/HTML, form pháp lý, bộ cài, đổi phiên bản, sửa Topology/Rtt) và không đổi chức năng xuất CSV hiện có của MainForm.
- So sánh: nếu hai lần quét khác chế độ (Fast/Deep) thì **không so sánh cổng mở** và có cảnh báo; thiết bị chỉ khớp theo tên máy mà đã đổi IP (không có MAC) được xếp "Chưa xác định" thay vì tự ghép — chủ ý thận trọng để không kết luận sai.
- Chưa chạy trên Windows thật và chưa gửi tới Slack thật; mã báo cáo PDF/HTML của bản kỹ sư tập tự không được xem xét.
- Báo cáo HTML khảo sát mạng của dự án (`ReportBuilder`, tab Báo cáo) **giữ nguyên**; báo cáo HTML của màn so sánh là phần thêm riêng, không thay đổi `ReportBuilder`.

## Cập nhật phần mềm qua GitHub Releases

Nút: **Cài đặt > CẬP NHẬT PHẦN MỀM > Kiểm tra cập nhật** (hoặc Ctrl+K "Kiểm tra cập nhật phần mềm"). Mặc định cũng tự kiểm tra nền mỗi 12 giờ khi mở app (chỉ hiện thông báo, không tự cài).

Thiết lập một lần:
1. Sửa `AppInfo.UpdateRepo` (Core/AppInfo.cs) thành `chu-so-huu/ten-repo`, hoặc đặt `update.repo=chu-so-huu/ten-repo` trong `%AppData%\HachihiNetworkScanner\settings.ini`. Repo phải **public** (API không cần token).
2. Mỗi lần phát hành: tăng `Major/Minor/Patch` trong AppInfo, build, tạo Release trên GitHub với tag `vX.Y.Z` (trùng số phiên bản trong exe) và đính kèm file `HachihiNetworkScanner.exe`.
3. Khuyến nghị đính kèm thêm `HachihiNetworkScanner.exe.sha256` (hoặc `SHA256SUMS.txt`) — app sẽ xác minh mã băm; GitHub cũng tự cung cấp `digest` cho asset.

Cách hoạt động: tìm release mới nhất -> hiện nội dung + hỏi xác nhận -> tải về %TEMP% -> kiểm tra SHA256, đúng là file .exe, và phiên bản trong file khớp tag -> app thoát, bản mới ghi đè bản cũ (xin quyền Admin nếu thư mục cài là Program Files), giữ bản cũ ở `.exe.bak`, rồi tự mở lại.
Chỉ chấp nhận HTTPS tới github.com / githubusercontent.com. Không tự cập nhật khi chưa có xác nhận.

## Ngôn ngữ Việt / English

- Cài đặt > **NGÔN NGỮ / LANGUAGE**: Tiếng Việt (mặc định) hoặc English; lưu khoá `ui.lang` (vi|en) trong settings.ini; đổi có hiệu lực ngay.
- Cách hoạt động: mã nguồn giữ chuỗi tiếng Việt làm khoá; bảng dịch nằm ở `UI/I18n.En.cs` (cặp "Việt", "Anh"). Ở chế độ English, `UI/I18n.cs` dịch nhãn/nút/tab/menu/cột bảng/hộp thoại/chữ tự vẽ/thông báo, và dịch cả báo cáo xuất ra (HTML, CSV, tệp CSV gửi Slack, tin Telegram/Webhook). Chế độ Tiếng Việt không đổi gì.
- Thêm/sửa chuỗi: sửa cặp tương ứng trong `I18n.En.cs`. Chuỗi mới chưa có bản dịch sẽ hiển thị tiếng Việt (không lỗi).
- Lưu ý khi viết code: đừng so sánh logic theo `Text` tiếng Việt của control (ở English chữ đã đổi).
- Kiểm thử: `tests\run-i18n-tests.bat`.

## Cấu hình GitHub đang dùng (repo haihoanggmail/scanip)

- Cập nhật app: `AppInfo.UpdateRepo = "haihoanggmail/scanip"`. Release phải có tag `vX.Y.Z` (trùng số phiên bản trong exe) và file `NetworkScanner.exe` (nên kèm `NetworkScanner.exe.sha256`). `build-release.ps1` tự tạo thư mục `release\` gồm 3 file này + `oui.csv`.
- Danh sách hãng/loại thiết bị: file `oui.csv` ở gốc repo (nhánh main), định dạng IEEE: `Registry,Assignment,Organization Name,Organization Address`, ví dụ `MA-L,286FB9,"Tên hãng","Địa chỉ"` (Assignment = 6 ký tự MA-L, 7 = MA-M, 9 = MA-S, viết hoa, không dấu `:`). Sửa file này trên GitHub rồi người dùng bấm **Cài đặt > Cập nhật OUI** (nút duy nhất: tải bảng chính thức từ IEEE + oui.csv bổ sung từ GitHub; một nguồn lỗi không ảnh hưởng nguồn kia; file không đổi thì báo "đã là bản mới nhất") là có danh sách mới (lưu ở `%AppData%\HachihiNetworkScanner\oui_custom.csv`, nạp ngay, thắng các nguồn khác).
- Thứ tự nạp OUI (sau ghi đè trước): dữ liệu IEEE tải về (AppData) -> `oui.csv` cạnh exe -> `oui_custom.csv` (GitHub). Cuối cùng mới tới bảng nhúng sẵn và `Constants.MacPrefixDb`.
- Khi biên dịch (`dich.bat`) exe nằm cùng thư mục với `oui.csv`; bộ cài Inno Setup cũng đã copy `oui.csv` kèm exe.
- Đổi URL oui.csv: `AppInfo.OuiCsvUrl` hoặc khoá `oui.github.url` trong settings.ini (chỉ nhận HTTPS tới GitHub).

- Công tắc **VI | EN** nằm ở góc phải trên cùng của thanh tiêu đề (bên phải ô IP Máy / WAN IP): bấm nửa còn lại là đổi NGAY, không cần khởi động lại (cũng đổi được trong Cài đặt). Cơ chế: I18n nhớ chữ Việt gốc của từng control nên dịch/hoàn tác tức thì.

## Hiệu năng (v15)
- Chế độ Tiếng Việt: lớp dịch gần như không tốn gì (hàm dịch thoát ngay). Chế độ English: KHÔNG còn vòng lặp định kỳ. Việc dịch chạy theo sự kiện (control mới thêm, chữ đổi sang tiếng Việt, đổi tab, form mới mở, đổi ngôn ngữ), mỗi lần một lượt rồi tự dừng (tối đa ~1 lượt/giây); danh sách lớn chỉ dịch dòng mới.
- Bảng hãng (OUI) nạp ở luồng nền ngay khi mở app (trước đây nạp lúc quét lần đầu / mở Cài đặt), regex rút gọn tên hãng dựng sẵn và có cache; kết quả tên hãng không đổi (đã đối chiếu 39.000 dòng).

## Sơ đồ mạng khi máy cắm vào router phụ (v17)
- Trước đây tab "Sơ đồ mạng" luôn coi gateway mặc định của Windows là ROUTER CHÍNH. Nếu máy cắm vào router phụ (double NAT) thì sơ đồ bị ngược.
- Nay app dò các bước nhảy LAN bằng ping TTL (1.1.1.1, dự phòng 8.8.8.8, tối đa 6 hop, chạy nền, tối đa 1 lần/90 giây). Hop riêng tư ngoài cùng được coi là ROUTER CHÍNH, các hop bên trong là "Router Phụ". Thiết bị được gắn theo dải mạng của router.
- Nếu router không trả lời TTL-exceeded, hoặc hop đầu khác gateway (VPN...), sơ đồ quay về cách vẽ cũ.
- Mã: `NetworkUtils.TraceLocalHops/RefreshUpstreamAsync`, `TopologyPanel.ResolveRouterChain`. Test: `tests/TopologyChainTest.cs` (define TOPO_TESTS).
