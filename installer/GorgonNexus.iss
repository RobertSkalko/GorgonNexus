#define MyAppName "Gorgon Nexus"
#define MyAppPublisher "Robert Skalko"
#define MyAppExeName "GorgonNexus.exe"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

[Setup]
AppId={{B7E4A0F2-3E1B-4C7D-9F1A-6D2C8B4E7A10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\GorgonNexus
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\artifacts
OutputBaseFilename=GorgonNexusSetup-{#MyAppVersion}
SetupIconFile=..\src\GorgonNexus.App\Assets\GorgonNexus.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\framework\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "redist\windowsdesktop-runtime-win-x64.exe"; Flags: dontcopy

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function FolderHasDesktopRuntime(const Root: String): Boolean;
var
  FindRec: TFindRec;
  Pattern: String;
  SearchRoot: String;
begin
  Result := False;
  SearchRoot := Root;
  if (Length(SearchRoot) > 0) and (SearchRoot[Length(SearchRoot)] = '\') then
  begin
    SearchRoot := Copy(SearchRoot, 1, Length(SearchRoot) - 1);
  end;

  Pattern := SearchRoot + '\shared\Microsoft.WindowsDesktop.App\10.*';
  if not FindFirst(Pattern, FindRec) then
  begin
    Exit;
  end;

  try
    repeat
      if (FindRec.Attributes and $10) <> 0 then
      begin
        Result := True;
        Exit;
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

function NeedsDesktopRuntime(): Boolean;
var
  Root: String;
begin
  Result := True;
  if FolderHasDesktopRuntime(ExpandConstant('{pf64}\dotnet')) then
  begin
    Result := False;
    Exit;
  end;

  Root := GetEnv('DOTNET_ROOT');
  if (Root <> '') and FolderHasDesktopRuntime(Root) then
  begin
    Result := False;
    Exit;
  end;

  if FolderHasDesktopRuntime(ExpandConstant('{localappdata}\Microsoft\dotnet')) then
  begin
    Result := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  InstallerPath: String;
  ResultCode: Integer;
begin
  if (CurStep <> ssPostInstall) or not NeedsDesktopRuntime() then
  begin
    Exit;
  end;

  ExtractTemporaryFile('windowsdesktop-runtime-win-x64.exe');
  InstallerPath := ExpandConstant('{tmp}\windowsdesktop-runtime-win-x64.exe');

  if (not ShellExec('runas', InstallerPath, '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode)) or
     ((ResultCode <> 0) and (ResultCode <> 1638) and (ResultCode <> 1641) and (ResultCode <> 3010)) then
  begin
    MsgBox('Gorgon Nexus needs the .NET 10 Desktop Runtime. Install it from https://dotnet.microsoft.com/download/dotnet/10.0, then start Gorgon Nexus again.', mbError, MB_OK);
    Exit;
  end;

  if NeedsDesktopRuntime() then
  begin
    MsgBox('The .NET 10 Desktop Runtime could not be confirmed after installation. If Gorgon Nexus does not start, install the runtime from https://dotnet.microsoft.com/download/dotnet/10.0.', mbError, MB_OK);
  end;
end;
