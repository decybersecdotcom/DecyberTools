#define MyAppName "Decyber Tools"
#ifndef MyAppVersion
  #error Usa GENERAR-INSTALADOR.ps1, que indica la version.
#endif
#define MyAppPublisher "Decybersec"
#define MyAppExeName "DecyberTools.exe"

[Setup]
AppId={{A3377A6C-C733-4B8A-B8F8-7C83456FBA31}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Decyber Tools
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=installer
OutputBaseFilename=WinGetbydecybersec-setup
SetupIconFile=Assets\DecyberTools.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Flags: unchecked

; Hasta la 4.0 la aplicacion estaba en la raiz; ahora esta en "app" y en la raiz queda el lanzador.
[InstallDelete]
Type: files; Name: "{app}\DecyberTools.dll"
Type: files; Name: "{app}\DecyberTools.pdb"
Type: files; Name: "{app}\DecyberTools.deps.json"
Type: files; Name: "{app}\DecyberTools.runtimeconfig.json"

[Files]
Source: "dist\DecyberTools\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Ejecutar {#MyAppName}"; Flags: nowait postinstall skipifsilent
; Cuando lo lanza la propia aplicacion para actualizarse, se vuelve a abrir sin preguntar y sin permisos de administrador.
Filename: "{app}\{#MyAppExeName}"; Flags: nowait runasoriginaluser; Check: IsUpdate

[Code]
function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:ACTUALIZAR|0}') = '1';
end;
