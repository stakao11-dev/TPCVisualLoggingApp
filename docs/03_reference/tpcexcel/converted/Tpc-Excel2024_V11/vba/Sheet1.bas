Attribute VB_Name = "Sheet1"
Attribute VB_Base = "0{00020820-0000-0000-C000-000000000046}"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = True
Attribute VB_TemplateDerived = False
Attribute VB_Customizable = True
' ↓ ActiveXのCommandButton1～3をフォームコントロールのボタンに置換したため、
'   従来の Sheets(SHEETNAME1).CommandButtonN.Enabled = True/False がそのまま動くようにする口 (2026/11)
Public Property Get CommandButton1() As CFormButton
    Set CommandButton1 = New CFormButton
    CommandButton1.Init Me.Buttons("CommandButton1")
End Property
Public Property Get CommandButton2() As CFormButton
    Set CommandButton2 = New CFormButton
    CommandButton2.Init Me.Buttons("CommandButton2")
End Property
Public Property Get CommandButton3() As CFormButton
    Set CommandButton3 = New CFormButton
    CommandButton3.Init Me.Buttons("CommandButton3")
End Property

' ボタンで動く手続き(V10 までの CommandButton1_Click～3_Click)は、
' 標準モジュール SheetButtons に移した (V11, 2026/11)

Private Sub CommandButton4_Click()
 Application.ScreenUpdating = False
 Data_Clear
 Application.ScreenUpdating = True
End Sub

