// Compile this test with Free Pascal. It never runs setup or the real uninstaller.
program TestUpgrade;
{$mode delphi}
{$assertions on}

type
  TMessageKind = (mbInformation, mbError);
  TButtons = (MB_YESNO, MB_OK);
  TAnswer = (IDYES, IDNO, IDOK);
var
  Installed, RegistrationRemoved, Prepared, Prompted, Attempted, Reported: Boolean;
  Answer: TAnswer;
  UninstallResult: DWORD;

function IsISPackageInstalled: Boolean;
begin
  Result := Installed;
end;

function MsgBox(const Message: String; Kind: TMessageKind; Buttons: TButtons): TAnswer;
begin
  if Kind = mbInformation then begin
    Assert(Buttons = MB_YESNO);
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

  Assert(InitializeSetup() = Expected, Scenario + ': setup result');
  Assert(Prepared = Expected, Scenario + ': dependency setup');
  Assert(Prompted = PreviousVersion, Scenario + ': prompt');
  Assert(Attempted = (PreviousVersion and (Choice = IDYES)), Scenario + ': removal');
  Assert(Reported = (Attempted and not Expected), Scenario + ': error message');
  WriteLn('Passed: ', Scenario);
end;

begin
  Check('Uninstaller failed', True, IDYES, 1, False, False);
  Check('Failure after registration removal', True, IDYES, 1, True, False);
  Check('Old registration remains', True, IDYES, 0, False, False);
  Check('Removal declined', True, IDNO, 0, False, False);
  Check('Removal succeeded', True, IDYES, 0, True, True);
  Check('Clean machine', False, IDNO, 0, False, True);
end.
