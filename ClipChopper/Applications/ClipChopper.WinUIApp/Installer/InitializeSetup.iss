const
  TermsParameter = 'AcceptMicrosoftTerms';
var
  RemovalFailed: Boolean;

function InitializeSetup: Boolean;
begin
  RemovalFailed := False;
  // Silent setup skips the license page. Never infer consent from /SILENT.
  Result := not WizardSilent() or (ExpandConstant('{param:' + TermsParameter + '|no}') = 'yes');
  if not Result then begin
    Log('Silent setup requires /' + TermsParameter + '=yes.');
    Exit;
  end;
  // Only collect prerequisites for the Ready page. Setup installs them later.
  PrepareDependencies;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID <> wpReady then
    Exit;

  Result := False;
  if not RemovalFailed and IsISPackageInstalled() then begin
    if SuppressibleMsgBox('Setup must remove the previous version of {#MyAppSetupName} to continue.'#13#13 +
      'Remove it now?', mbInformation, MB_YESNO, IDNO) <> IDYES then
      Exit;

    // A failed uninstall can remove the registration. Do not retry on another Install click.
    RemovalFailed := (UninstallISPackage() <> 0) or IsISPackageInstalled();
  end;
  if RemovalFailed then begin
    SuppressibleMsgBox('Setup could not confirm removal of the previous version of {#MyAppSetupName}.'#13#13 +
      'If Windows Settings still lists the app, uninstall it there. Then run setup again.', mbError, MB_OK, IDOK);
    Exit;
  end;

  Result := True;
end;
