; The trial installer of tools/installer/trial-inno.ps1 (ticket 6.1, AD-32). Not the installer of MediaStation (ticket 6.4).
; It asks two questions: does Exec give the exit code of a program in install and uninstall, and does a form of
; InitializeUninstall take a check box of our own. The form is built and read, but never shown.
; The trial runs it only with /VERYSILENT. It writes its facts to {param:trialroot}\result.txt.
;
; ISCC /DTrialAppId=<app id> /DTrialStub=<stub.exe> /O<folder> trial-inno.iss
; Parameters of the setup and of the uninstaller: /trialroot=<folder> (the setup stops without it) /stubcode=<n>. Uninstaller only: /tick=1 /abortonfail=1.

#ifndef TrialAppId
  #error TrialAppId is not defined
#endif
#ifndef TrialStub
  #error TrialStub is not defined
#endif

[Setup]
AppId={#TrialAppId}
AppName=MediaStation Inno trial
AppVersion=0.0.0
DefaultDirName={param:trialroot}\app
SetupArchitecture=x64
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
OutputBaseFilename=trial-setup

[Files]
Source: "{#TrialStub}"; DestDir: "{app}"; DestName: "stub.exe"

[Code]
function Root: String;
begin
  Result := ExpandConstant('{param:trialroot}');
end;

procedure Note(const Line: String);
begin
  SaveStringToFile(Root + '\result.txt', Line + #13#10, True);
end;

// Without the folder of the trial, {app} would be a folder in the root of a drive.
function InitializeSetup: Boolean;
begin
  Result := Root <> '';
end;

// The exit code of the stub, or -1 when it did not start: then Exec puts a Windows error in Code, and the errors 20 to 23 look like codes of a mode.
function RunStub(const Phase: String): Integer;
var
  Code: Integer;
  Ok: Boolean;
begin
  Code := -1;
  Ok := Exec(ExpandConstant('{app}\stub.exe'),
    '--exit=' + ExpandConstant('{param:stubcode|98}') + ' "--log=' + Root + '\stub.log"',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
  Note(Format('%s ok=%d code=%d', [Phase, Ord(Ok), Code]));
  if Ok then Result := Code else Result := -1;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Key: String;
begin
  if CurStep = ssPostInstall then begin
    RunStub('install');
    Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#TrialAppId}_is1';
    Note(Format('key-at-postinstall=%d', [Ord(RegKeyExists(HKCU, Key))]));
    // One question at uninstall (E06-REQ-12): with /SILENT, Inno does not add its own question.
    // /trialroot is there for a person who removes a leftover entry of a killed trial from Apps.
    RegWriteStringValue(HKCU, Key, 'UninstallString', '"' + ExpandConstant('{uninstallexe}') + '" "/trialroot=' + Root + '" /SILENT');
  end;
end;

function InitializeUninstall: Boolean;
var
  Form: TSetupForm;
  Box: TNewCheckBox;
  First: Boolean;
begin
  Form := CreateCustomForm(420, 200, False, False);
  try
    Form.Caption := 'trial';
    Box := TNewCheckBox.Create(Form);
    Box.Parent := Form;
    Box.SetBounds(ScaleX(16), ScaleY(80), ScaleX(380), ScaleY(20));
    Box.Caption := 'delete my data';
    First := Box.Checked;
    Box.Checked := ExpandConstant('{param:tick|0}') = '1';
    Note(Format('uninstall-form default=%d read=%d visible=%d silent=%d', [Ord(First), Ord(Box.Checked), Ord(Form.Visible), Ord(UninstallSilent)]));
  finally
    Form.Free;
  end;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if CurUninstallStep = usUninstall then begin
    // AD-32: with /abortonfail=1 a code other than 0 and 23 stops the uninstall here, before Inno removes a file or the entry.
    Code := RunStub('uninstall');
    if (Code <> 0) and (Code <> 23) and (ExpandConstant('{param:abortonfail|0}') = '1') then begin
      Note('uninstall-abort');
      Abort;
    end;
  end;
  if CurUninstallStep = usDone then Note('uninstall-done');
end;
