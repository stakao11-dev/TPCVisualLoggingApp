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

Public Sub CommandButton1_Click()
 Call retain_data
 Call chg_sys
 Call load_retain_data
End Sub
Public Sub CommandButton2_Click()
    Dim fname As String
    Application.ScreenUpdating = False  '
'    fname = LoadCsvFile(SHEETNAME1, "A3:B4098", "ﾛｷﾞﾝｸﾞﾃﾞｰﾀﾌｧｲﾙを開く", 2)
    fname = LoadCsvFile(SHEETNAME1, "A3:B" & ENDADD1, "ﾛｷﾞﾝｸﾞﾃﾞｰﾀﾌｧｲﾙを開く", 2)
    If fname <> "" Then
        Worksheets(SHEETNAME1).Range("G4").Value = fname
    End If
    Application.ScreenUpdating = True  '
End Sub
Public Sub CommandButton3_Click()
 If ((IsEmpty(ActiveSheet.Cells(3, 1).Value)) Or _
    (IsEmpty(ActiveSheet.Cells(3, 2).Value))) Then
  MsgBox "データが未設定の可能性があります。"
 Else
  Call retain_data
  If (1 = sheet_chk()) Then
   Call draw_graph
  Else
   'MsgBox "シートの不足があります。解析方法を再度選択してください。"
   Application.DisplayAlerts = False
    For i = Sheets.Count To 1 Step -1
     If Not (Sheets(i).Name = SHEETNAME1 Or Sheets(i).Name = SHEETNAME2) Then
      Sheets(i).Delete
     End If
    Next i
   Application.DisplayAlerts = True
  End If
 End If
End Sub

Private Sub CommandButton4_Click()
 Application.ScreenUpdating = False
 Data_Clear
 Application.ScreenUpdating = True
End Sub
