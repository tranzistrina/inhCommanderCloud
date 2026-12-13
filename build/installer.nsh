!macro customUnInstall
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM "inhCommander Cloud.exe" /T /F'
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "inhCommander Cloud"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "inhcommander-desktop"
!macroend
