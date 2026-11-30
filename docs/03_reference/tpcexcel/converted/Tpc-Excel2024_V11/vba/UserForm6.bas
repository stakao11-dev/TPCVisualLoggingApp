Attribute VB_Name = "UserForm6"
Attribute VB_Base = "0{B55193D2-DD26-4BA7-9B40-2A8BD6EAEBF1}{6506CA68-79BC-4E60-B52C-3B5A50841B51}"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Attribute VB_TemplateDerived = False
Attribute VB_Customizable = False
Option Explicit

Private Sub CommandButton2_Click()
Application.ScreenUpdating = False  '画面再描画禁止
Dim rtctim As Integer
UserForm6.Hide
If Not IsNumeric(UserForm6.TextBox1.Value) Then
  Application.ScreenUpdating = False
  MsgBox "数値を入力してください"
  Exit Sub
End If
 Worksheets(SHEETNAME1).Range(RTCPOINT).Value = TextBox1.Text
 rtctim = TextBox1.Text
 Call speedcalc(Worksheets(SHEETNAME1).Range(FILENAMEPOINT).Value, rtctim)
 Call retain_data
Application.ScreenUpdating = True   '画面描画有効
End Sub

