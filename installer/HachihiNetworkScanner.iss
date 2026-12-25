; Inno Setup 6 - https://jrsoftware.org/isinfo.php
; Phiên bản được đọc thẳng từ file exe (nguồn duy nhất: Core\AppInfo.cs) nên không phải sửa ở đây.
; Build:  ISCC.exe installer\HachihiNetworkScanner.iss   (sau khi đã build exe, xem build-release.ps1)

#define MyAppName "Hachihi Network Scanner"
#define MyAppExe  "HachihiNetworkScanner.exe"
#define MyAppPub  "HACHIHI"
#define MyAppUrl  "https://hachihi.vn"
#define MyAppVer  GetVersionNumbersString("..\" + MyAppExe)

[Setup]
AppId={{B7E0D1A4-6C1E-4F8B-9A27-5D3F2C8E91A0}
AppName={#MyAppName}
AppVersion={#MyAppVer}
AppVerName={#MyAppName} {#MyAppVer}
AppPublisher={#MyAppPub}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}
DefaultDirName={autopf}\HachihiNetworkScanner
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=HachihiNetworkScanner_Setup_{#MyAppVer}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\{#MyAppExe}
VersionInfoVersion={#MyAppVer}
VersionInfoCompany={#MyAppPub}
VersionInfoDescription={#MyAppName} Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Ứng dụng không cần quyền admin -> cài theo từng người dùng được, tự nâng quyền nếu người dùng chọn cài cho mọi người
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=6.1sp1
; Ký số trình cài đặt: đặt SignTool trong Inno (Tools > Configure Sign Tools) tên "hachihisign" rồi bỏ dấu ; ở dòng dưới.
; SignTool=hachihisign $f
; SignedUninstaller=yes

[Languages]
Name: "vietnamese"; MessagesFile: "compiler:Languages\Vietnamese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion
; Bảng OUI mở rộng (tuỳ chọn): đặt oui.csv cạnh exe nếu muốn ghi đè dữ liệu nhúng sẵn
Source: "..\oui.csv"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
