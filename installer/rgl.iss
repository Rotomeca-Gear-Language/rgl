; Installateur « en ligne » de rgl pour Windows (Inno Setup 6).
;
; Il copie rgl.exe (un seul fichier, .NET inclus), l'ajoute au PATH de l'utilisateur (en proposant de retirer un autre
; « rgl » déjà dans le PATH), puis lance « rgl setup --no-path » qui télécharge les dépendances — Zig, OpenSSL et Doxygen,
; SHA-256 vérifié — dans %LOCALAPPDATA%\rgl\tools : une connexion Internet est donc nécessaire à l'installation, pas à
; l'utilisation. Il peut aussi installer l'extension Visual Studio Code et propose d'ouvrir la documentation à la fin.
;
; Construction (depuis la racine du dépôt) :
;     cd tools
;     dotnet run publish.cs                  -> ..\dist\rgl.exe
;     cd ..
;     ISCC.exe installer\rgl.iss             -> installer\Output\rgl-setup-<version>.exe
; Réglages (ISCC.exe /DNom=valeur …) :
;     Architecture  x64os (défaut) ou arm64 ; OutputSuffix : ajouté au nom de l'installateur (-arm64)
;     AppVersion  la version annoncée, la même que « rgl --version » (A.a-beta.1) : la release la passe toujours
;     SourceExe   l'exécutable à copier (..\dist\rgl.exe par défaut)
;     VsixFile    le .vsix de l'extension (editors\vscode) : sans lui, l'installateur ne propose pas l'extension
;     DocUrl      la page de documentation que la page de fin propose d'ouvrir

#ifndef AppVersion
  #define AppVersion "A.a-beta.1"
#endif
#ifndef Architecture
  ; x64os : seulement Windows x64 ; « arm64 » pour l'installateur de Windows sur ARM (ISCC /DArchitecture=arm64 /DOutputSuffix=-arm64).
  #define Architecture "x64os"
#endif
#ifndef OutputSuffix
  #define OutputSuffix ""
#endif
#ifndef DocUrl
  #define DocUrl "https://rotomeca-gear-language.github.io/rgl/accueil.html"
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
OutputBaseFilename=rgl-setup-{#AppVersion}{#OutputSuffix}
SetupIconFile=..\assets\rgl.ico
UninstallDisplayIcon={app}\rgl.exe
; Une page qui résume la répartition des licences, puis le texte de l'EUPL (le compilateur).
InfoBeforeFile=licences.txt
LicenseFile=..\LICENSE
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed={#Architecture}
ArchitecturesInstallIn64BitMode={#Architecture}
ChangesEnvironment=yes
CloseApplications=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "addtopath"; Description: "Ajouter RGL au &PATH (pour taper « rgl » depuis n'importe quel dossier)"
Name: "downloadtools"; Description: "Installer les &dépendances (Zig, OpenSSL, Doxygen) maintenant (nécessaire pour compiler ; connexion Internet requise)"
#ifdef VsixFile
Name: "vscode"; Description: "Installer l'extension &Visual Studio Code de RGL"; Check: VsCodeFound
#endif
Name: "associate"; Description: "Associer les fichiers &.rgl et .forge à RGL"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSING.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
; Les textes complets des licences (le release y ajoute ThirdPartyNotices.txt de .NET).
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs
; L'icône des fichiers .rgl et .forge (celle de rgl.exe est celle du programme lui-même).
Source: "..\assets\rgl-item.ico"; DestDir: "{app}"; Flags: ignoreversion
#ifdef VsixFile
Source: "{#VsixFile}"; DestDir: "{app}"; DestName: "rgl.vsix"; Flags: ignoreversion
#endif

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
Root: HKA; Subkey: "Software\Classes\RGL.Source\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\rgl-item.ico"; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Forge"; ValueType: string; ValueName: ""; ValueData: "Fichier forge RGL"; Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\RGL.Forge\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\rgl-item.ico"; Tasks: associate

[Run]
Filename: "{#DocUrl}"; Description: "Ouvrir la documentation de RGL dans le navigateur"; Flags: postinstall shellexec skipifsilent

[Code]
const
  UserEnvironment = 'Environment';
  MachineEnvironment = 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment';
  ToolsHint = 'Les dépendances (Zig, OpenSSL, Doxygen) n''ont pas pu être installées (pas de connexion Internet ?).' + #13#10 +
              'RGL est installé : relancez plus tard « rgl setup » dans un terminal pour les récupérer.';
  DoxygenHint = 'Zig est installé, mais pas Doxygen : « rgl doc --cpp » ne marchera pas tant que vous n''aurez pas relancé « rgl setup ».';
  VsCodeHint = 'L''extension Visual Studio Code n''a pas pu être installée. Installez le fichier rgl.vsix du dossier de RGL depuis Visual Studio Code.';
  NewTerminalHint = 'Ouvrez un nouveau terminal pour que « rgl » soit reconnu : ceux qui sont déjà ouverts gardent l''ancien PATH.';

var
  ToolsFailed: Boolean;
  DoxygenMissing: Boolean;
  VsCodeFailed: Boolean;

// Développe les %VARIABLES% d'une entrée du PATH.
function ExpandEnvironment(const S: string): string;
var
  Rest: string;
  P, Q: Integer;
begin
  Result := '';
  Rest := S;
  while True do
  begin
    P := Pos('%', Rest);
    if P = 0 then Break;
    Result := Result + Copy(Rest, 1, P - 1);
    Rest := Copy(Rest, P + 1, Length(Rest));
    Q := Pos('%', Rest);
    if Q = 0 then
    begin
      Result := Result + '%';
      Break;
    end;
    Result := Result + GetEnv(Copy(Rest, 1, Q - 1));
    Rest := Copy(Rest, Q + 1, Length(Rest));
  end;
  Result := Result + Rest;
end;

// Vrai si deux entrées du PATH désignent le même dossier (sans casse, avec ou sans « \ » final, variables développées).
function SameDirectory(const A, B: string): Boolean;
begin
  Result := CompareText(RemoveBackslashUnlessRoot(ExpandEnvironment(A)), RemoveBackslashUnlessRoot(ExpandEnvironment(B))) = 0;
end;

// Sépare les entrées d'un PATH : celles qui contiennent un rgl.exe autre que celui de cette installation vont dans Foreign
// (une par ligne) ; le résultat est le PATH sans elles.
function SplitPath(const Paths: string; var Foreign: string): string;
var
  Rest, Entry: string;
  P: Integer;
begin
  Result := '';
  Rest := Paths;
  while Rest <> '' do
  begin
    P := Pos(';', Rest);
    if P = 0 then
    begin
      Entry := Rest;
      Rest := '';
    end
    else
    begin
      Entry := Copy(Rest, 1, P - 1);
      Rest := Copy(Rest, P + 1, Length(Rest));
    end;
    Entry := Trim(Entry);
    if Entry = '' then Continue;
    if (not SameDirectory(Entry, ExpandConstant('{app}'))) and
       FileExists(AddBackslash(ExpandEnvironment(Entry)) + 'rgl.exe') then
      Foreign := Foreign + Entry + #13#10
    else
    begin
      if Result <> '' then Result := Result + ';';
      Result := Result + Entry;
    end;
  end;
end;

// Avant la copie : si un autre « rgl » est dans le PATH, il serait trouvé avant celui-ci (le PATH de la machine passe avant celui
// de l'utilisateur, et ce dossier-ci est ajouté à la fin) : on propose de le retirer du PATH. Aucun fichier n'est supprimé.
// Une installation silencieuse ne retire rien.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  UserPaths, MachinePaths, UserKept, MachineKept, UserForeign, MachineForeign: string;
begin
  Result := '';
  if not WizardIsTaskSelected('addtopath') then Exit;
  if RegQueryStringValue(HKCU, UserEnvironment, 'Path', UserPaths) then
    UserKept := SplitPath(UserPaths, UserForeign);
  if RegQueryStringValue(HKLM, MachineEnvironment, 'Path', MachinePaths) then
    MachineKept := SplitPath(MachinePaths, MachineForeign);
  if (UserForeign = '') and (MachineForeign = '') then Exit;

  if SuppressibleMsgBox('Un autre « rgl » est déjà dans le PATH :' + #13#10#13#10 + UserForeign + MachineForeign + #13#10 +
       'Il serait utilisé à la place de celui que vous installez. Le retirer du PATH ?' + #13#10 +
       '(Ses fichiers ne sont pas supprimés.)', mbConfirmation, MB_YESNO, IDNO) <> IDYES then Exit;

  if UserForeign <> '' then
    RegWriteExpandStringValue(HKCU, UserEnvironment, 'Path', UserKept);
  if MachineForeign <> '' then
  begin
    if IsAdminInstallMode then
      RegWriteExpandStringValue(HKLM, MachineEnvironment, 'Path', MachineKept)
    else
      MsgBox('Une entrée est dans le PATH de la machine : seul un administrateur peut l''en retirer.' + #13#10 +
             'Relancez l''installation en administrateur, ou retirez-la à la main.', mbInformation, MB_OK);
  end;
end;

#ifdef VsixFile
// Vrai si la commande « code » de Visual Studio Code est utilisable.
function VsCodeFound: Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'), '/C code --version', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;
#endif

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

// Installe les dépendances par « rgl setup » (sans toucher au PATH : l'installateur s'en est déjà chargé), puis l'extension.
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('downloadtools') then
  begin
    WizardForm.StatusLabel.Caption := 'Installation des dépendances (Zig, OpenSSL, Doxygen)...';
    if not Exec(ExpandConstant('{app}\rgl.exe'), 'setup --no-path', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode)
       or (ResultCode <> 0) then
      ToolsFailed := True
#if Architecture != "arm64"
    // Doxygen n'existe que pour x64 : sur ARM, son absence est normale.
    else if not FileExists(ExpandConstant('{localappdata}\rgl\tools\doxygen\doxygen.exe')) then
      DoxygenMissing := True
#endif
    ;
  end;
#ifdef VsixFile
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('vscode') then
  begin
    WizardForm.StatusLabel.Caption := 'Installation de l''extension Visual Studio Code...';
    if not Exec(ExpandConstant('{cmd}'), ExpandConstant('/C code --install-extension "{app}\rgl.vsix" --force'), '', SW_HIDE, ewWaitUntilTerminated, ResultCode)
       or (ResultCode <> 0) then
      VsCodeFailed := True;
  end;
#endif
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Notice: string;
begin
  if CurPageID <> wpFinished then Exit;
  if WizardIsTaskSelected('addtopath') then
    WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + #13#10#13#10 + NewTerminalHint;
  Notice := '';
  if ToolsFailed then
    Notice := ToolsHint
  else if DoxygenMissing then
    Notice := DoxygenHint;
  if VsCodeFailed then
  begin
    if Notice <> '' then Notice := Notice + #13#10#13#10;
    Notice := Notice + VsCodeHint;
  end;
  if Notice <> '' then
    MsgBox(Notice, mbInformation, MB_OK);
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
