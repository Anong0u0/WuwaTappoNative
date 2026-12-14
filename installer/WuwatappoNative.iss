#define MyAppName "Wuwatappo Native"
#ifndef MyVersion
  #define MyVersion "0.3.5"
#endif
#ifndef MyDisplayVersion
  #define MyDisplayVersion MyVersion
#endif
#ifndef MyFileVersion
  #define MyFileVersion "0.3.5.0"
#endif
#ifndef MySourceDir
  #define MySourceDir "..\publish\app-" + MyVersion
#endif

[Setup]
AppId={{A7C3F6D2-5B1E-4E8A-9C2D-8F4B6A1D3E57}
AppName={#MyAppName}
AppVersion={#MyDisplayVersion}
AppPublisher=Wuwatappo Native
; 使用 {autopf} 而不是固定的 {localappdata}：
;   - “为所有用户安装”时解析到 {commonpf}\Wuwatappo Native，卸载信息和快捷方式不会指向某个用户的 LocalAppData；
;   - “仅当前用户安装”时解析到 {localappdata}\Programs\Wuwatappo Native，保留原来的默认位置。
; 用户可以在目录页自行更改 {app}；卸载程序、开始菜单和桌面快捷方式都基于 {app}/{group}/{autodesktop}，
; 会自动跟随安装模式和自定义路径。
DefaultDirName={autopf}\Wuwatappo Native
UsePreviousAppDir=yes
DisableDirPage=no
DisableProgramGroupPage=yes
; 必须显式指定分组名；否则 Inno Setup 会回退到字面量“(Default)”文件夹。
DefaultGroupName={#MyAppName}
; 默认管理员模式；安装模式对话框可选择“为所有用户安装（推荐）”或“仅当前用户”标准权限安装。
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
; 旧版本是以 lowest 安装的；不能沿用旧安装模式，否则 admin 默认值不会生效。
UsePreviousPrivileges=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=WuwatappoNative-{#MyDisplayVersion}-Setup
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\WuwatappoNative.exe
Compression=lzma2
SolidCompression=yes
; 暖色/奶油色向导：左侧大图与右上角小图都由仓库内素材生成，不引入外部依赖。
; 同时提供多个 DPI 尺寸，Inno Setup 会按当前缩放比例自动选择最接近的一张。
WizardStyle=modern
; Inno Setup 默认跳过欢迎页；这里显式开启，让左侧大幅插画和欢迎文案出现在第一步。
DisableWelcomePage=no
WizardImageFile=..\assets\installer\wizard-large-*.png
WizardSmallImageFile=..\assets\installer\wizard-small-*.png
WizardImageStretch=yes
SetupLogging=yes
CloseApplications=yes
CloseApplicationsFilter=WuwatappoNative.exe
RestartApplications=no
VersionInfoVersion={#MyFileVersion}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyFileVersion}
VersionInfoDescription={#MyAppName} 安装包

[Files]
Source: "{#MySourceDir}\WuwatappoNative.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; {group}/{autodesktop} 是模式自适应常量：所有用户安装写入公共开始菜单/桌面，仅当前用户安装写入当前用户目录。
; 快捷方式始终指向实际选择的 {app}，因此自定义安装目录不会断开。
; 桌面快捷方式改由完成页选项按需创建（默认不创建）。
Name: "{group}\{#MyAppName}"; Filename: "{app}\WuwatappoNative.exe"; WorkingDir: "{app}"

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""WuwatappoNative"" /F"; Flags: runhidden; RunOnceId: "DeleteAutoStartTask"
Filename: "{sys}\reg.exe"; Parameters: "delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v WuwatappoNative /f"; Flags: runhidden; RunOnceId: "DeleteRunValue"

[UninstallDelete]
; 完成页代码创建的桌面快捷方式不在 Inno 的安装日志里，需要显式清理。
Type: files; Name: "{autodesktop}\{#MyAppName}.lnk"

[Messages]
; 覆盖 Inno Setup 默认英文文案，保持 Tappo 的暖色、轻松语气。
SetupAppTitle=Wuwatappo Native 安装程序
SetupWindowTitle=Wuwatappo Native 安装程序
UninstallAppTitle=Wuwatappo Native 卸载程序
UninstallAppFullTitle=卸载 %1
ButtonBack=< 上一步(&B)
ButtonNext=下一步(&N) >
ButtonInstall=安装(&I)
ButtonOK=确定
ButtonCancel=取消
ButtonYes=是(&Y)
ButtonNo=否(&N)
ButtonFinish=完成(&F)
ButtonBrowse=浏览(&B)...
ButtonWizardBrowse=浏览(&R)...
ButtonNewFolder=新建文件夹(&M)
WelcomeLabel1=欢迎使用WuwaTappoNative
WelcomeLabel2=即将安装 [name] {#MyDisplayVersion}。%n%nNavive重构Tappo，更轻，更快，更好用。%n%n安装前建议先退出正在运行的 Wuwatappo Native；安装程序也会帮你确认。
ClickNext=点击“下一步”继续，或点击“取消”退出安装。
WizardSelectDir=选择安装位置
SelectDirDesc=把 Tappo 安顿在哪里？
SelectDirLabel3=安装程序会把 [name] 放进下面的文件夹。%n你可以点击“浏览”选择其他位置。
SelectDirBrowseLabel=确认后点击“下一步”；想换一个文件夹，请点击“浏览”。
DiskSpaceMBLabel=至少需要 [mb] MB 的可用空间。
WizardReady=准备安装
ReadyLabel1=准备就绪，[name] 期待和你见面。
ReadyLabel2a=点击“安装”开始；想再检查安装位置，可以点击“上一步”。
ReadyLabel2b=点击“安装”开始。
ReadyMemoDir=安装位置：
ReadyMemoGroup=开始菜单文件夹：
WizardPreparing=正在准备
PreparingDesc=正在准备安装 [name]……
WizardInstalling=正在安装
InstallingLabel=正在安抚团子，请稍候……
FinishedHeadingLabel=欢迎！小可爱们已经准备好了
FinishedLabel=安装完成！%n%n[name] 已经准备就绪，可以从开始菜单启动。%n%n下面可以选择开机自动启动（默认开启）、添加桌面快捷方式，以及安装完成后启动。
FinishedLabelNoIcons=安装完成！%n%n[name] 已经准备就绪。%n%n下面可以选择开机自动启动（默认开启）、添加桌面快捷方式，以及安装完成后启动。
ClickFinish=点击“完成”退出安装程序，然后去和你的桌宠朋友们打个招呼吧。
StatusClosingApplications=正在关闭正在运行的程序……
StatusCreateDirs=正在创建文件夹……
StatusExtractFiles=正在解压文件……
StatusCreateIcons=正在创建快捷方式……
StatusSavingUninstall=正在保存卸载信息……
StatusRunProgram=正在完成安装……
StatusRollback=正在回滚更改……
StatusUninstalling=正在卸载 %1……
ConfirmUninstall=确定要卸载 %1 吗？%n%n用户设置、日志和缓存不会被删除。
SetupAppRunningError=检测到 %1 正在运行。%n%n请先从托盘退出程序，再点击“确定”重试，或点击“取消”退出。
UninstallAppRunningError=检测到 %1 正在运行。%n%n请先从托盘退出程序，再点击“确定”重试，或点击“取消”退出。
ExitSetupTitle=退出安装
ExitSetupMessage=安装还没有完成。现在退出，程序将不会安装。%n%n确定要退出安装程序吗？

[Code]
var
  AutoStartCheck: TNewCheckBox;
  DesktopIconCheck: TNewCheckBox;
  LaunchAppCheck: TNewCheckBox;

function InstallerOptionsFile: String;
begin
  Result := ExpandConstant('{localappdata}\WuwatappoNative\installer-options.txt');
end;

procedure SaveAutoStartChoice(Enabled: Boolean);
var
  Path: String;
begin
  Path := InstallerOptionsFile;
  ForceDirectories(ExtractFileDir(Path));
  if Enabled then
    SaveStringToFile(Path, '1', False)
  else
    SaveStringToFile(Path, '0', False);
end;

procedure SetAutoStart(Enabled: Boolean);
var
  ResultCode: Integer;
  RunValue: String;
begin
  SaveAutoStartChoice(Enabled);
  if Enabled then
  begin
    RunValue := '"' + ExpandConstant('{app}\WuwatappoNative.exe') + '"';
    RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
      'WuwatappoNative', RunValue);
    { 旧版可能留下最高权限计划任务；统一先写 Run，程序下次启动会按 RunAsAdmin 再迁移。 }
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "WuwatappoNative" /F',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end
  else
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
      'WuwatappoNative');
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "WuwatappoNative" /F',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;

procedure SetDesktopShortcut(Enabled: Boolean);
var
  LinkPath: String;
begin
  LinkPath := ExpandConstant('{autodesktop}\{#MyAppName}.lnk');
  if Enabled then
    CreateShellLink(LinkPath, '启动 {#MyAppName}',
      ExpandConstant('{app}\WuwatappoNative.exe'), '', ExpandConstant('{app}'),
      '', 0, SW_SHOWNORMAL)
  else
    DeleteFile(LinkPath);
end;

procedure AutoStartCheckClick(Sender: TObject);
begin
  SetAutoStart(AutoStartCheck.Checked);
end;

procedure DesktopIconCheckClick(Sender: TObject);
begin
  SetDesktopShortcut(DesktopIconCheck.Checked);
end;

procedure CreateFinishedOptions;
var
  OptionsTop: Integer;
begin
  if AutoStartCheck <> nil then Exit;

  OptionsTop := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(18);

  AutoStartCheck := TNewCheckBox.Create(WizardForm.FinishedPage);
  AutoStartCheck.Parent := WizardForm.FinishedPage;
  AutoStartCheck.Left := WizardForm.FinishedLabel.Left;
  AutoStartCheck.Width := WizardForm.FinishedLabel.Width;
  AutoStartCheck.Top := OptionsTop;
  AutoStartCheck.Height := ScaleY(24);
  AutoStartCheck.Caption := '开机自动启动';
  AutoStartCheck.Checked := True;
  AutoStartCheck.Font.Name := WizardForm.FinishedLabel.Font.Name;
  AutoStartCheck.Font.Size := WizardForm.FinishedLabel.Font.Size;
  AutoStartCheck.Font.Color := WizardForm.FinishedLabel.Font.Color;
  AutoStartCheck.OnClick := @AutoStartCheckClick;

  DesktopIconCheck := TNewCheckBox.Create(WizardForm.FinishedPage);
  DesktopIconCheck.Parent := WizardForm.FinishedPage;
  DesktopIconCheck.Left := AutoStartCheck.Left;
  DesktopIconCheck.Width := AutoStartCheck.Width;
  DesktopIconCheck.Top := OptionsTop + ScaleY(28);
  DesktopIconCheck.Height := ScaleY(24);
  DesktopIconCheck.Caption := '添加到桌面快捷方式';
  DesktopIconCheck.Checked := False;
  DesktopIconCheck.Font.Name := WizardForm.FinishedLabel.Font.Name;
  DesktopIconCheck.Font.Size := WizardForm.FinishedLabel.Font.Size;
  DesktopIconCheck.Font.Color := WizardForm.FinishedLabel.Font.Color;
  DesktopIconCheck.OnClick := @DesktopIconCheckClick;

  { 三个完成页选项统一用 TNewCheckBox，Left/Width/Top 间距一致，避免内置“启动”复选框缩进不同。 }
  LaunchAppCheck := TNewCheckBox.Create(WizardForm.FinishedPage);
  LaunchAppCheck.Parent := WizardForm.FinishedPage;
  LaunchAppCheck.Left := AutoStartCheck.Left;
  LaunchAppCheck.Width := AutoStartCheck.Width;
  LaunchAppCheck.Top := OptionsTop + ScaleY(56);
  LaunchAppCheck.Height := ScaleY(24);
  LaunchAppCheck.Caption := '安装完成后启动 {#MyAppName}';
  LaunchAppCheck.Checked := True;
  LaunchAppCheck.Font.Name := WizardForm.FinishedLabel.Font.Name;
  LaunchAppCheck.Font.Size := WizardForm.FinishedLabel.Font.Size;
  LaunchAppCheck.Font.Color := WizardForm.FinishedLabel.Font.Color;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpFinished then
  begin
    CreateFinishedOptions;
    SetAutoStart(AutoStartCheck.Checked);
    SetDesktopShortcut(DesktopIconCheck.Checked);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  { 静默安装不会显示完成页，仍按默认选项应用：开启自启、不建桌面快捷方式。 }
  if (CurStep = ssPostInstall) and WizardSilent then
  begin
    SetAutoStart(True);
    SetDesktopShortcut(False);
  end;
end;

function IsUnsafeInstallDir(Dir: String): Boolean;
var
  D, Drive, DriveRoot, UserProfile, UsersRoot: String;
  I, Slashes: Integer;
begin
  Result := False;
  D := Trim(Dir);
  while (Length(D) > 3) and (D[Length(D)] = '\') do
    Delete(D, Length(D), 1);
  if D = '' then
  begin
    Result := True;
    Exit;
  end;

  { 磁盘根目录：C:\、D:\ 等。 }
  Drive := ExtractFileDrive(D);
  if Drive <> '' then
  begin
    DriveRoot := Drive;
    if Copy(DriveRoot, Length(DriveRoot), 1) <> '\' then
      DriveRoot := DriveRoot + '\';
    if (CompareText(D, Drive) = 0) or (CompareText(D, DriveRoot) = 0) then
    begin
      Result := True;
      Exit;
    end;
  end;

  { UNC 共享根目录：\\server\share。 }
  if Copy(D, 1, 2) = '\\' then
  begin
    Slashes := 0;
    for I := 1 to Length(D) do
      if D[I] = '\' then Inc(Slashes);
    if Slashes <= 3 then
    begin
      Result := True;
      Exit;
    end;
  end;

  if CompareText(D, ExpandConstant('{win}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{sys}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{commonpf}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{commonpf32}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{commonpf64}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{userpf}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{localappdata}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{userappdata}')) = 0 then begin Result := True; Exit; end;
  if CompareText(D, ExpandConstant('{commonappdata}')) = 0 then begin Result := True; Exit; end;

  UserProfile := ExtractFileDir(ExtractFileDir(ExpandConstant('{localappdata}')));
  UsersRoot := ExtractFileDir(UserProfile);
  if CompareText(D, UserProfile) = 0 then begin Result := True; Exit; end;
  if CompareText(D, UsersRoot) = 0 then begin Result := True; Exit; end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if IsUnsafeInstallDir(ExpandConstant('{app}')) then
    Result := '安装目录不能是磁盘根目录或系统目录。请选择一个单独的子文件夹，例如 C:\Program Files\Wuwatappo Native。';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    if IsUnsafeInstallDir(WizardDirValue) then
    begin
      MsgBox('安装目录不能是磁盘根目录或系统目录。请换一个单独的子文件夹，例如 C:\Program Files\Wuwatappo Native。',
        mbError, MB_OK);
      Result := False;
    end;
  end;
  { 完成页的“安装完成后启动”由自定义复选框控制；静默安装不会进入完成页。 }
  if (CurPageID = wpFinished) and (LaunchAppCheck <> nil) and LaunchAppCheck.Checked then
    ShellExec('', ExpandConstant('{app}\WuwatappoNative.exe'), '',
      ExpandConstant('{app}'), SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

procedure InitializeWizard;
begin
  { 让欢迎页/完成页的标题跟随 Tappo 的暖棕色；TColor 为 $BBGGRR。 }
  WizardForm.WelcomeLabel1.Font.Color := $002D456E;
  WizardForm.FinishedHeadingLabel.Font.Color := $002D456E;
end;

function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;

  if CheckForMutexes('Local\WuwatappoNative.SingleInstance.v1') then
  begin
    if MsgBox('检测到 Wuwatappo Native 正在运行。安装前需要关闭它，是否现在关闭并继续？', mbConfirmation, MB_YESNO) = IDNO then
    begin
      Result := False;
      Exit;
    end;
    if (not Exec('taskkill.exe', '/IM WuwatappoNative.exe /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
    begin
      if IsAdmin then
      begin
        MsgBox('无法自动关闭 Wuwatappo Native，可能它正以管理员权限运行。请先从托盘退出程序，再重新运行安装包。', mbError, MB_OK);
        Result := False;
      end
      else if MsgBox('当前为标准权限，无法自动结束管理员模式运行的桌宠。请先手动退出桌宠后继续安装；是否仍继续？', mbConfirmation, MB_YESNO) = IDNO then
        Result := False;
    end;
  end;
end;
