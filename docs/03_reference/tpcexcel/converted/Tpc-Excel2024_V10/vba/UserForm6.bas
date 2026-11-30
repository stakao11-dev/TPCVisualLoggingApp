Attribute VB_Name = "UserForm6"
Attribute VB_Base = "0{F8F2625E-015C-4B87-A903-20A4439D380A}{C1D18991-9ABF-4084-8FD3-D7AE9C61F88D}"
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

