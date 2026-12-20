; Installateur « en ligne » de rgl pour Windows (Inno Setup 6).
;
; Il copie rgl.exe (un seul fichier, .NET inclus), l'ajoute au PATH de l'utilisateur, puis lance « rgl setup --no-path »
; qui télécharge Zig et OpenSSL (SHA-256 vérifié) dans %LOCALAPPDATA%\rgl\tools : une connexion Internet est donc
; nécessaire à l'installation, pas à l'utilisation.
;
; Construction (depuis la racine du dépôt) :
;     cd tools
;     dotnet run publish.cs                  -> ..\dist\rgl.exe
;     cd ..
;     ISCC.exe installer\rgl.iss             -> installer\Output\rgl-setup-<version>.exe
; La version se règle avec :  ISCC.exe /DAppVersion=1.0.0 installer\rgl.iss

#ifndef AppVersion
  #define AppVersion "0.0.2"
#endif
#ifndef SourceExe
  #define SourceExe "..\dist\rgl.exe"
#endif

[Setup]
AppId={{6D1B6A2E-4F0B-4C57-9E0A-5C7D3E8B1A42}
AppName=RGL
AppVersion={#AppVersion}
AppVerName=RGL {#AppVersion}
AppPublisher=Rotomeca
AppPublisherURL=https://github.com/Rotomeca-Gear-Language/rgl
DefaultDirName={autopf}\RGL
DefaultGroupName=RGL
DisableProgramGroupPage=yes
; Par défaut une installation pour l'utilisateur seul (pas de droits administrateur) ; l'écran de choix permet « tous les utilisateurs ».
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Output
OutputBaseFilename=rgl-setup-{#AppVersion}
SetupIconFile=..\assets\rgl.ico
UninstallDisplayIcon={app}\rgl.exe
LicenseFile=..\LICENSE
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ChangesEnvironment=yes
CloseApplications=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "addtopath"; Description: "Ajouter RGL au &PATH (pour taper « rgl » depuis n'importe quel dossier)"
Name: "downloadtools"; Description: "Télécharger &Zig et OpenSSL maintenant (nécessaire pour compiler ; connexion Internet requise)"
Name: "associate"; Description: "Associer les fichiers &.rgl et .forge à RGL"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
; Ajout au PATH : le dossier de rgl.exe est ajouté à la fin du PATH de l'utilisateur (ou de la machine en installation pour tous), une seule fois.
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; \
    Tasks: addtopath; Check: NeedsPath(False) and not IsAdminInstallMode
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Control\Session Manager\Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; \
    Tasks: addtopath; Check: NeedsPath(True) and IsAdminInstallMode

; Associations de fichiers (dans la classe de l'utilisateur ou de la machine selon le mode d'installation).
Root: HKA; Subkey: "Software\Classes\.rgl"; ValueType: string; ValueName: ""; ValueData: "RGL.Source"; Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\.forge"; ValueType: string; ValueName: ""; ValueData: "RGL.Forge"; Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Source"; ValueType: string; ValueName: ""; ValueData: "Fichier source RGL"; Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Source\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\rgl.exe,0"; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Forge"; ValueType: string; ValueName: ""; ValueData: "Fichier forge RGL"; Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Forge\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\rgl.exe,0"; Tasks: associate

[Code]
const
  ToolsHint = 'Zig et OpenSSL n''ont pas pu être installés (pas de connexion Internet ?).' + #13#10 +
              'RGL est installé : relancez plus tard « rgl setup » dans un terminal pour les récupérer.';

var
  ToolsFailed: Boolean;

// Vrai si le dossier d'installation n'est pas déjà dans le PATH concerné (comparaison sans casse, avec ou sans « \ » final).
function NeedsPath(Machine: Boolean): Boolean;
var
  Paths, Wanted: string;
  Ok: Boolean;
begin
  if Machine then
    Ok := RegQueryStringValue(HKLM, 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment', 'Path', Paths)
  else
    Ok := RegQueryStringValue(HKCU, 'Environment', 'Path', Paths);
  if not Ok then
  begin
    Result := True;
    Exit;
  end;
  Wanted := ExpandConstant('{app}');
  Paths := ';' + Uppercase(Paths) + ';';
  Result := (Pos(';' + Uppercase(Wanted) + ';', Paths) = 0) and
            (Pos(';' + Uppercase(Wanted) + '\;', Paths) = 0);
end;

// Télécharge Zig / OpenSSL par « rgl setup » (sans toucher au PATH : l'installateur s'en est déjà chargé).
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('downloadtools') then
  begin
    WizardForm.StatusLabel.Caption := 'Téléchargement de Zig et d''OpenSSL...';
    if not Exec(ExpandConstant('{app}\rgl.exe'), 'setup --no-path', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode)
       or (ResultCode <> 0) then
      ToolsFailed := True;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and ToolsFailed then
    MsgBox(ToolsHint, mbInformation, MB_OK);
end;

// Retire le dossier d'installation du PATH (utilisateur, puis machine).
procedure RemoveFromPath(Root: Integer; const SubKey: string);
var
  Paths, Wanted: string;
  P: Integer;
begin
  if not RegQueryStringValue(Root, SubKey, 'Path', Paths) then Exit;
  Wanted := ExpandConstant('{app}');
  P := Pos(';' + Uppercase(Wanted), ';' + Uppercase(Paths));
  if P = 0 then Exit;
  // P est la position dans « ;Paths » : le dossier commence à P dans Paths. On retire le dossier et le « ; » qui le suit.
  Delete(Paths, P, Length(Wanted) + 1);
  RegWriteExpandStringValue(Root, SubKey, 'Path', Paths);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ToolsDir: string;
begin
  if CurUninstallStep = usUninstall then
  begin
    RemoveFromPath(HKCU, 'Environment');
    if IsAdminInstallMode then
      RemoveFromPath(HKLM, 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    // Zig et OpenSSL sont dans le dossier de l'utilisateur, pas dans le dossier d'installation : on demande avant de les retirer.
    ToolsDir := ExpandConstant('{localappdata}\rgl');
    if DirExists(ToolsDir) and
       (MsgBox('Supprimer aussi le cache de RGL (Zig, OpenSSL, objets compilés) ?' + #13#10 + ToolsDir,
               mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
      DelTree(ToolsDir, True, True, True);
  end;
end;
