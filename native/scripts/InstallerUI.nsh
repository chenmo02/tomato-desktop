; 使用预览稿的 96 DPI 坐标，插画按两倍分辨率打包。
!macro Place Control X Y W H
 System::Call 'kernel32::MulDiv(i ${X},i $SetupDpi,i 96)i.R0'
 System::Call 'kernel32::MulDiv(i ${Y},i $SetupDpi,i 96)i.R1'
 System::Call 'kernel32::MulDiv(i ${W},i $SetupDpi,i 96)i.R2'
 System::Call 'kernel32::MulDiv(i ${H},i $SetupDpi,i 96)i.R3'
 System::Call 'user32::MoveWindow(p ${Control},i R0,i R1,i R2,i R3,i 1)'
!macroend

!macro RoundControl Control Diameter
 System::Call 'kernel32::MulDiv(i ${Diameter},i $SetupDpi,i 96)i.R4'
 IntOp $R2 $R2 + 1
 IntOp $R3 $R3 + 1
 System::Call 'gdi32::CreateRoundRectRgn(i 0,i 0,i R2,i R3,i R4,i R4)p.R5'
 System::Call 'user32::SetWindowRgn(p ${Control},p R5,i 1)'
!macroend

Function InitSetupWindow
 System::Call 'user32::GetDpiForWindow(p $HWNDPARENT)i.s'
 Pop $SetupDpi
 CreateFont $TitleFont "Microsoft YaHei UI" 21 700
 CreateFont $BodyFont "Microsoft YaHei UI" 11 400
 CreateFont $ButtonFont "Microsoft YaHei UI" 12 500
 InitPluginsDir
 File /oname=$PLUGINSDIR\art.bmp "InstallerArt.bmp"
 File /oname=$PLUGINSDIR\done.bmp "InstallerDone.bmp"
 System::Call 'user32::GetWindowLongW(p $HWNDPARENT,i -16)i.r0'
 IntOp $0 $0 & 0xFF3FFFFF
 System::Call 'user32::SetWindowLongW(p $HWNDPARENT,i -16,i r0)'
 SetCtlColors $HWNDPARENT "" FFFFFF
 ShowWindow $mui.Header.Background ${SW_HIDE}
 ShowWindow $mui.Header.Text ${SW_HIDE}
 ShowWindow $mui.Header.SubText ${SW_HIDE}
 ShowWindow $mui.Branding.Background ${SW_HIDE}
 ShowWindow $mui.Branding.Text ${SW_HIDE}
 ShowWindow $mui.Line.Standard ${SW_HIDE}
 ShowWindow $mui.Line.FullWindow ${SW_HIDE}
 ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
 StrCpy $SetupAction "安装"
 ${If} $0 != ""
  StrCpy $SetupAction "更新"
 ${EndIf}
FunctionEnd

Function .onGUIEnd
 ${NSD_FreeBitmap} $SetupBitmap
 System::Call 'gdi32::DeleteObject(p $TitleFont)'
 System::Call 'gdi32::DeleteObject(p $BodyFont)'
 System::Call 'gdi32::DeleteObject(p $ButtonFont)'
FunctionEnd

Function SizeSetupWindow
 StrCpy $0 421
 ${If} $OptionsOpen == 1
  StrCpy $0 538
 ${EndIf}
 System::Call 'kernel32::MulDiv(i 560,i $SetupDpi,i 96)i.R2'
 System::Call 'kernel32::MulDiv(i r0,i $SetupDpi,i 96)i.R3'
 System::Call 'user32::SystemParametersInfoW(i 48,i 0,@r1,i 0)'
 System::Call '*$1(i.r2,i.r3,i.r4,i.r5)'
 IntOp $4 $4 + $2
 IntOp $4 $4 - $R2
 IntOp $4 $4 / 2
 IntOp $5 $5 + $3
 IntOp $5 $5 - $R3
 IntOp $5 $5 / 2
 System::Call 'user32::SetWindowPos(p $HWNDPARENT,p 0,i r4,i r5,i R2,i R3,i 0x34)'
 System::Call 'user32::MoveWindow(p $SetupDialog,i 0,i 0,i R2,i R3,i 1)'
 !insertmacro RoundControl $HWNDPARENT 32
FunctionEnd

!macro SetupText Style Text Font Color X Y W H
 System::Call 'user32::CreateWindowExW(i 0,w "STATIC",w "${Text}",i ${Style},i 0,i 0,i 0,i 0,p $SetupDialog,p 0,p 0,p 0)p.r1'
 SendMessage $1 ${WM_SETFONT} ${Font} 0
 SetCtlColors $1 ${Color} FFFFFF
 !insertmacro Place $1 ${X} ${Y} ${W} ${H}
!macroend

!macro SetupHeader Art Title Subtitle
 SetCtlColors $SetupDialog "" FFFFFF
 !insertmacro Place $mui.Button.Next -120 -80 80 24
 !insertmacro Place $mui.Button.Back -120 -80 80 24
 !insertmacro Place $mui.Button.Cancel -120 -80 80 24
 ShowWindow $mui.Button.Back ${SW_HIDE}
 ShowWindow $mui.Button.Cancel ${SW_HIDE}
 StrCpy $OptionsOpen 0
 Call SizeSetupWindow
 ${NSD_FreeBitmap} $SetupBitmap
 System::Call 'user32::CreateWindowExW(i 0,w "STATIC",p 0,i 0x5000020E,i 0,i 0,i 0,i 0,p $SetupDialog,p 0,p 0,p 0)p.r1'
 !insertmacro Place $1 104 45 352 136
 ${NSD_SetStretchedBitmap} $1 "$PLUGINSDIR\${Art}.bmp" $SetupBitmap
 !insertmacro SetupText 0x50000201 "${Title}" $TitleFont 202124 10 196 540 40
 !insertmacro SetupText 0x50000201 "${Subtitle}" $BodyFont 5F6368 10 244 540 24
!macroend

!macro SetupButton Text X Y W H Fore Back Action
 nsDialogs::CreateControl STATIC "${DEFAULT_STYLES}|${SS_NOTIFY}|${SS_CENTER}|${SS_CENTERIMAGE}" 0 0 0 1 1 "${Text}"
 Pop $1
 !insertmacro Place $1 ${X} ${Y} ${W} ${H}
 SendMessage $1 ${WM_SETFONT} $ButtonFont 0
 SetCtlColors $1 ${Fore} ${Back}
 ${NSD_OnClick} $1 ${Action}
!macroend

!macro SetupPageLayout Art Title Subtitle Primary
 nsDialogs::Create 1044
 Pop $SetupDialog
 ${If} $SetupDialog == error
  Quit
 ${EndIf}
 !insertmacro SetupHeader "${Art}" "${Title}" "${Subtitle}"
 !insertmacro SetupButton "" 0 0 510 44 FFFFFF FFFFFF MoveSetupWindow
 !insertmacro SetupButton "×" 516 10 34 34 5F6368 FFFFFF CloseSetup
 !insertmacro SetupButton "${Primary}" 182 298 196 46 FFFFFF 1A73E8 NextSetupPage
 !insertmacro RoundControl $1 46
 ${NSD_SetText} $mui.Button.Next "${Primary}"
!macroend

Function NextSetupPage
 Pop $0
 System::Call 'user32::PostMessageW(p $HWNDPARENT,i ${WM_COMMAND},i 1,i 0)'
FunctionEnd

Function CloseSetup
 Pop $0
 System::Call 'user32::PostMessageW(p $HWNDPARENT,i ${WM_CLOSE},i 0,i 0)'
FunctionEnd

Function MoveSetupWindow
 Pop $0
 System::Call 'user32::ReleaseCapture()'
 SendMessage $HWNDPARENT ${WM_NCLBUTTONDOWN} 2 0
FunctionEnd

Function SetupPage
 ${If} $IsElevationChild == 1
  Call ValidateInstallLocation
  ${If} ${Errors}
   MessageBox MB_OK|MB_ICONEXCLAMATION "$DirectoryMessage" /SD IDOK
   SetErrorLevel 3
   Quit
  ${EndIf}
  Abort
 ${EndIf}
 StrCpy $8 "收纳桌面图标，从任务栏一键打开。"
 ${If} $SetupAction == "更新"
  StrCpy $8 "更新会关闭旧版番茄桌面，保留收纳内容和设置。"
 ${EndIf}
 !insertmacro SetupPageLayout art "$SetupAction番茄桌面" "$8" "立即$SetupAction"
 ${NSD_CreateLink} 0 0 1 1 "自定义安装  ﹀"
 Pop $OptionsLink
 !insertmacro Place $OptionsLink 233 362 98 24
 SendMessage $OptionsLink ${WM_SETFONT} $BodyFont 0
 SetCtlColors $OptionsLink 0B57D0 FFFFFF
 ${NSD_OnClick} $OptionsLink ToggleLocation
 !insertmacro SetupText 0x50000200 "安装位置" $BodyFont 202124 62 424 200 24
 ${NSD_CreateLink} 0 0 1 1 "使用默认位置"
 Pop $ResetLink
 !insertmacro Place $ResetLink 406 424 96 24
 SendMessage $ResetLink ${WM_SETFONT} $BodyFont 0
 SetCtlColors $ResetLink 0B57D0 FFFFFF
 ${NSD_OnClick} $ResetLink ResetInstallDirectory
 ${NSD_CreateDirRequest} 0 0 1 1 "$INSTDIR"
 Pop $DirectoryField
 !insertmacro Place $DirectoryField 62 456 350 30
 SendMessage $DirectoryField ${WM_SETFONT} $BodyFont 0
 ${NSD_Edit_SetTextLimit} $DirectoryField 259
 ${NSD_CreateBrowseButton} 0 0 1 1 "浏览(&B)…"
 Pop $BrowseButton
 !insertmacro Place $BrowseButton 420 455 78 32
 SendMessage $BrowseButton ${WM_SETFONT} $BodyFont 0
 ${NSD_OnClick} $BrowseButton BrowseInstallDirectory
 !insertmacro SetupText 0x50000200 "程序和 Data 保存在同一目录。系统目录需要管理员授权。" $BodyFont 5F6368 62 495 460 24
 Call ShowLocation
 nsDialogs::Show
FunctionEnd

Function ToggleLocation
 Pop $0
 IntOp $OptionsOpen $OptionsOpen ^ 1
 Call ShowLocation
FunctionEnd

Function ShowLocation
 ShowWindow $DirectoryField $OptionsOpen
 ShowWindow $BrowseButton $OptionsOpen
 ShowWindow $ResetLink $OptionsOpen
 Call SizeSetupWindow
 ${If} $OptionsOpen == 1
  ${NSD_SetText} $OptionsLink "自定义安装  ︿"
  ${NSD_SetFocus} $DirectoryField
 ${Else}
  ${NSD_SetText} $OptionsLink "自定义安装  ﹀"
 ${EndIf}
FunctionEnd

Function StyleInstallProgress
 StrCpy $SetupDialog $mui.InstFilesPage
 ShowWindow $mui.InstFilesPage.Text ${SW_HIDE}
 !insertmacro SetupHeader art "正在$SetupAction番茄桌面" "请稍候，$SetupAction即将完成。"
 ShowWindow $mui.InstFilesPage.ProgressBar ${SW_HIDE}
 System::Call 'user32::CreateWindowExW(i 0,w "msctls_progress32",p 0,i 0x50000001,i 0,i 0,i 0,i 0,p $SetupDialog,p 0,p 0,p 0)p.s'
 Pop $ProgressBar
 !insertmacro Place $ProgressBar 96 305 368 6
 System::Call 'uxtheme::SetWindowTheme(p $ProgressBar,w "",w "")'
 SendMessage $ProgressBar ${PBM_SETBARCOLOR} 0 0xE8731A
 SendMessage $ProgressBar 0x2001 0 0xFFEDE0
 !insertmacro SetupText 0x50000200 "正在准备$SetupAction…" $BodyFont 5F6368 96 323 310 24
 StrCpy $ProgressLabel $1
 !insertmacro SetupText 0x50000202 "0%" $BodyFont 5F6368 410 323 54 24
 StrCpy $ProgressPercent $1
FunctionEnd

Function CompletePage
 IfAbort 0 +2
  Abort
 !insertmacro SetupPageLayout done "$SetupAction完成" "你可以从桌面或开始菜单打开番茄桌面。" "完成"
 ${If} $SetupIsAdmin == 0
  ${NSD_CreateCheckbox} 0 0 1 1 "运行番茄桌面"
  Pop $LaunchOption
  !insertmacro Place $LaunchOption 222 358 126 30
  SetCtlColors $LaunchOption 3C4043 FFFFFF
  SendMessage $LaunchOption ${WM_SETFONT} $BodyFont 0
  ${NSD_Check} $LaunchOption
 ${EndIf}
 nsDialogs::Show
FunctionEnd
