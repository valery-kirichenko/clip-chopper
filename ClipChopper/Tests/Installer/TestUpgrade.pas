// Compile this test with Free Pascal. It never runs setup or the real uninstaller.
program TestUpgrade;
{$mode delphi}
{$assertions on}

type
  TMessageKind = (mbInformation, mbError);
  TButtons = (MB_YESNO, MB_OK);
  TAnswer = (IDYES, IDNO, IDOK);
const
  wpLicense = 1;
  wpReady = 2;
var
  Silent: Boolean;
  Acceptance: String;
  Installed, RegistrationRemoved, Prepared, Prompted, Attempted, Reported: Boolean;
  Answer: TAnswer;
  UninstallResult: DWORD;

function WizardSilent: Boolean;
begin
  Result := Silent;
end;

function ExpandConstant(const Value: String): String;
begin
  Assert(Value = '{param:AcceptMicrosoftTerms|no}');
  Result := Acceptance;
end;

procedure Log(const Message: String);
begin
  WriteLn(Message);
end;

function IsISPackageInstalled: Boolean;
begin
  Result := Installed;
end;

function SuppressibleMsgBox(const Message: String; Kind: TMessageKind; Buttons: TButtons; Default: TAnswer): TAnswer;
begin
  if Kind = mbInformation then begin
    Assert((Buttons = MB_YESNO) and (Default = IDNO));
    Prompted := True;
    Result := Answer;
  end else begin
    Assert((Kind = mbError) and (Buttons = MB_OK) and (Message <> ''));
    Reported := True;
    Result := IDOK;
  end;
end;

function UninstallISPackage: DWORD;
begin
  Assert(Prompted and (Answer = IDYES));
  Attempted := True;
  Result := UninstallResult;
  if RegistrationRemoved then
    Installed := False;
end;

procedure PrepareDependencies;
begin
  Prepared := True;
end;

{$I ../../Applications/ClipChopper.WinUIApp/Installer/InitializeSetup.iss}

procedure Check(const Scenario: String; PreviousVersion: Boolean; Choice: TAnswer;
  ExitCode: DWORD; Removed, Expected: Boolean);
begin
  Installed := PreviousVersion;
  Answer := Choice;
  UninstallResult := ExitCode;
  RegistrationRemoved := Removed;
  Prepared := False;
  Prompted := False;
  Attempted := False;
  Reported := False;

  Assert(InitializeSetup() and Prepared, Scenario + ': collect prerequisites');
  Assert(NextButtonClick(wpLicense), Scenario + ': navigation');
  Assert(not Prompted and not Attempted, Scenario + ': removal before Install');
  Assert(NextButtonClick(wpReady) = Expected, Scenario + ': install decision');
  Assert(Prompted = PreviousVersion, Scenario + ': prompt');
  Assert(Attempted = (PreviousVersion and (Choice = IDYES)), Scenario + ': removal');
  Assert(Reported = (Attempted and not Expected), Scenario + ': error message');
  if Reported then begin
    Prompted := False;
    Attempted := False;
    Assert(not NextButtonClick(wpReady), Scenario + ': repeated Install after failure');
    Assert(not Prompted and not Attempted, Scenario + ': cannot retry partial removal');
  end;
  if PreviousVersion and (Choice = IDNO) then begin
    Prompted := False;
    Assert(not NextButtonClick(wpReady) and Prompted, Scenario + ': ask again after refusal');
  end;
  WriteLn('Passed: ', Scenario);
end;

begin
  Installed := True;
  Silent := True;
  Acceptance := 'no';
  Assert(not InitializeSetup(), 'Silent setup needs explicit acceptance');
  Assert(not Prepared and not Prompted and not Attempted and Installed);
  Acceptance := 'yes';
  Assert(InitializeSetup() and Prepared, 'Silent setup with acceptance');
  Assert(not Prompted and not Attempted and Installed);
  Silent := False;
  Acceptance := 'no';
  Check('Uninstaller failed', True, IDYES, 1, False, False);
  Check('Failure after registration removal', True, IDYES, 1, True, False);
  Check('Old registration remains', True, IDYES, 0, False, False);
  Check('Removal declined', True, IDNO, 0, False, False);
  Check('Removal succeeded', True, IDYES, 0, True, True);
  Check('Clean machine', False, IDNO, 0, False, True);
end.
