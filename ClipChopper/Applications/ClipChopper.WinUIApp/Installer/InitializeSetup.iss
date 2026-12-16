function InitializeSetup: Boolean;
begin
  Result := False;
  if IsISPackageInstalled() then begin
    if MsgBox('Setup must remove the previous version of {#MyAppSetupName} to continue.' +
      #13#13'Remove it now?', mbInformation, MB_YESNO) <> IDYES then
      Exit;

    if (UninstallISPackage() <> 0) or IsISPackageInstalled() then begin
      MsgBox('Setup could not remove the previous version of {#MyAppSetupName}.' +
        #13#13'Remove it in Windows Settings and run setup again.', mbError, MB_OK);
      Exit;
    end;
  end;

  PrepareDependencies;
  Result := True;
end;
