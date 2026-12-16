; https://github.com/DomGries/InnoDependencyInstaller
#include "CodeDependencies.iss"

[Setup]
#include "bin\BuildInfo.iss"
#define PublishPath AddBackslash(SourcePath) + "publish\"
#if DirExists(PublishPath + "runtimes") || !FileExists(PublishPath + "Microsoft.WindowsAppRuntime.Bootstrap.dll") || !FileExists(PublishPath + "libmediainfo.dll")
  #error Publish the app for win-x64 to an empty Installer\publish folder first.
#endif
#if FileExists(PublishPath + "ffmpeg.json") || FileExists(PublishPath + SettingsFileName) || FileExists(PublishPath + "config.json") || !FileExists(PublishPath + "LICENSE")
  #error Publish to a clean folder with LICENSE and no loose settings files.
#endif
#if !FileExists(PublishPath + NoticesFileName)
  #error Publish the third-party notices before compiling setup.
#endif
#define AppExe PublishPath + MyAppSetupName + ".exe"
#define ProductVersion GetFileProductVersion(AppExe)
#define MyAppVersion Copy(ProductVersion, 1, Pos("+", ProductVersion + "+") - 1)
#define MyAppPublisher 'Valery Kirichenko'
#define MyAppURL 'https://github.com/valery-kirichenko/clip-chopper'

AppName={#MyAppSetupName}
LicenseFile=bin\{#MicrosoftTermsFileName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppSetupName} {#MyAppVersion}
VersionInfoVersion={#GetVersionNumbersString(AppExe)}
VersionInfoProductTextVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
OutputBaseFilename={#MyAppSetupName}-{#MyAppVersion}
OutputManifestFile={#MyAppSetupName}-{#MyAppVersion}.manifest.txt
DefaultGroupName={#MyAppSetupName}
DefaultDirName={autopf}\{#MyAppSetupName}
UninstallDisplayIcon={app}\{#MyAppSetupName}.exe
OutputDir={#SourcePath}\bin
AllowNoIcons=yes
PrivilegesRequired=admin
MinVersion={#MinimumWindowsVersion}
SetupIconFile=../Assets/icon.ico
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/ultra64

[Messages]
WizardLicense=License terms
LicenseLabel=The original {#MyAppSetupName} code is licensed under MIT.
LicenseLabel3=Review the Microsoft terms before you continue. Cancel to keep your current version.
LicenseAccepted=I &accept the Microsoft terms
LicenseNotAccepted=I &do not accept the Microsoft terms

[Files]
; Ignore FFmpeg files left by an earlier publish.
Source: "publish\*"; DestDir: "{app}"; Excludes: "FFmpeg\*,ffmpeg.exe,ffprobe.exe,ffplay.exe,avcodec-*.dll,avdevice-*.dll,avformat-*.dll,avfilter-*.dll,avutil-*.dll,swresample-*.dll,swscale-*.dll,postproc-*.dll"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "UninsIS.dll"; Flags: dontcopy

[Icons]
Name: "{group}\{#MyAppSetupName}"; Filename: "{app}\{#MyAppSetupName}.exe"
Name: "{group}\{cm:UninstallProgram,{#MyAppSetupName}}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\{#MyAppSetupName}"; Filename: "{app}\{#MyAppSetupName}.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Run]
Filename: "{app}\{#MyAppSetupName}.exe"; Description: "{cm:LaunchProgram,{#MyAppSetupName}}"; Flags: unchecked nowait postinstall skipifsilent

[Code]
const
  ViewTerms = 'View full terms';
  ViewSummary = 'Show summary';
  TermsSummary =
    'Windows App SDK and Windows ML'#13#10 +
    'Choose "' + ViewTerms + '" to read the licenses included with these components.'#13#10#13#10 +
    'Windows SDK'#13#10 +
    'The Windows SDK terms apply to Microsoft.Windows.SDK.NET.dll and WinRT.Runtime.dll:'#13#10 +
    'https://learn.microsoft.com/en-us/legal/windows-sdk/license'#13#10#13#10 +
    'Other licenses'#13#10 +
    'See LICENSE and {#NoticesFileName} in the app folder after installation.';
var
  FullTerms: String;
  TermsButton: TNewButton;

procedure ToggleTerms(Sender: TObject);
begin
  if TermsButton.Caption = ViewTerms then begin
    WizardForm.LicenseMemo.Lines.Text := FullTerms;
    TermsButton.Caption := ViewSummary;
  end else begin
    WizardForm.LicenseMemo.Lines.Text := TermsSummary;
    TermsButton.Caption := ViewTerms;
  end;
end;

procedure InitializeWizard;
begin
  FullTerms := WizardForm.LicenseMemo.Lines.Text;
  WizardForm.LicenseMemo.Lines.Text := TermsSummary;
  TermsButton := TNewButton.Create(WizardForm);
  TermsButton.Parent := WizardForm.LicenseMemo.Parent;
  TermsButton.Caption := ViewTerms;
  TermsButton.Width := WizardForm.CalculateButtonWidth([ViewTerms, ViewSummary]);
  TermsButton.Height := WizardForm.NextButton.Height;
  TermsButton.Left := WizardForm.LicenseMemo.Left + WizardForm.LicenseMemo.Width - TermsButton.Width;
  WizardForm.LicenseAcceptedRadio.Width := WizardForm.LicenseMemo.Width - TermsButton.Width;
  WizardForm.LicenseNotAcceptedRadio.Width := WizardForm.LicenseAcceptedRadio.Width;
  TermsButton.Top := WizardForm.LicenseAcceptedRadio.Top;
  TermsButton.OnClick := @ToggleTerms;
end;

function DLLIsISPackageInstalled(AppId: string;
  Is64BitInstallMode, IsAdminInstallMode: DWORD): DWORD;
  external 'IsISPackageInstalled@files:UninsIS.dll stdcall setuponly';

function DLLCompareISPackageVersion(AppId, InstallingVersion: string;
  Is64BitInstallMode, IsAdminInstallMode: DWORD): longint;
  external 'CompareISPackageVersion@files:UninsIS.dll stdcall setuponly';

function DLLUninstallISPackage(AppId: string;
  Is64BitInstallMode, IsAdminInstallMode: DWORD): DWORD;
  external 'UninstallISPackage@files:UninsIS.dll stdcall setuponly';

// Wrapper for UninsIS.dll IsISPackageInstalled() function
// Returns true if package is detected as installed, or false otherwise
function IsISPackageInstalled(): Boolean;
begin
  result := DLLIsISPackageInstalled('{#MyAppSetupName}',  // AppId
    DWORD(Is64BitInstallMode()),                   // Is64BitInstallMode
    DWORD(IsAdminInstallMode())) = 1;              // IsAdminInstallMode
  if result then
    Log('UninsIS.dll - Package detected as installed')
  else
    Log('UninsIS.dll - Package not detected as installed');
end;

// Wrapper for UninsIS.dll CompareISPackageVersion() function
// Returns:
// < 0 if version we are installing is < installed version
// 0   if version we are installing is = installed version
// > 0 if version we are installing is > installed version
function CompareISPackageVersion(): LongInt;
begin
  result := DLLCompareISPackageVersion('{#MyAppSetupName}',  // AppId
    '{#MyAppVersion}',                                  // InstallingVersion
    DWORD(Is64BitInstallMode()),                      // Is64BitInstallMode
    DWORD(IsAdminInstallMode()));                     // IsAdminInstallMode
  if result < 0 then
    Log('UninsIS.dll - This version {#MyAppVersion} is older than installed version')
  else if result = 0 then
    Log('UninsIS.dll - This version {#MyAppVersion} is the same as installed version')
  else
    Log('UninsIS.dll - This version {#MyAppVersion} is newer than installed version');
end;

// Wrapper for UninsIS.dll UninstallISPackage() function
// Returns 0 for success, non-zero for failure
function UninstallISPackage(): DWORD;
begin
  result := DLLUninstallISPackage('{#MyAppSetupName}',  // AppId
    DWORD(Is64BitInstallMode()),                 // Is64BitInstallMode
    DWORD(IsAdminInstallMode()));                // IsAdminInstallMode
  if result = 0 then
    Log('UninsIS.dll - Installed package uninstall completed successfully')
  else
    Log('UninsIS.dll - installed package uninstall did not complete successfully');
end;



#define RuntimeDetected 42
function IsWindowsAppRuntimeInstalled(): Boolean;
var
  Params: String;
  ResultCode: Integer;
begin
  // The runtime is registered for the user who starts the app.
  Params := '-NoLogo -NoProfile -NonInteractive -Command "' +
    '$ErrorActionPreference = ''Stop''; $PSModuleAutoLoadingPreference = ''None''; ' +
    '$manager = [Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]::new(); ' +
    'foreach ($p in $manager.FindPackagesForUser('''', ''Microsoft.WindowsAppRuntime.{#WindowsAppRuntimeMajor}_8wekyb3d8bbwe'')) { ' +
    '$v = $p.Id.Version; ' +
    'if ($p.IsFramework -and $p.Id.Architecture -eq ''X64'' -and ' +
    '[version]::new($v.Major, $v.Minor, $v.Build, $v.Revision) -ge [version]''{#WindowsAppRuntimeVersion}.0'' ' +
    '-and $p.Status.VerifyIsOK()) { exit {#RuntimeDetected} } }; exit 0"';
  // Only an explicit match can skip the installer.
  Result := ExecAsOriginalUser(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    Params, ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = {#RuntimeDetected});
end;

procedure PrepareDependencies;
begin
  Dependency_AddDotNet100Desktop;
  Dependency_AddVC2015To2022;
  if not IsWindowsAppRuntimeInstalled() then
    Dependency_Add('windowsappruntimeinstall-x64.exe',
      '-q',
      'Windows App SDK Runtime {#WindowsAppRuntimeVersion}',
      'https://aka.ms/windowsappsdk/{#WindowsAppRuntimeChannel}/{#WindowsAppRuntimeVersion}/windowsappruntimeinstall-x64.exe',
      '', False, False, True);
end;

#include "InitializeSetup.iss"
