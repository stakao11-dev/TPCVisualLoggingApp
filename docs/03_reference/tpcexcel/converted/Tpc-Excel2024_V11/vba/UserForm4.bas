Attribute VB_Name = "UserForm4"
Attribute VB_Base = "0{7A9152F0-CD51-4C99-A773-D8F1A4BCD8EC}{526D0E39-CA42-482D-98E6-06EEA3EF8614}"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Attribute VB_TemplateDerived = False
Attribute VB_Customizable = False
Option Explicit

Private Sub CommandButton1_Click()    '再計算の反映ボタンで動作
Call 再計算
End Sub

Private Sub TextBox1_AfterUpdate()    'フォーカスが移り変わったときに値が
Call change1                          'よい値であるかを調べる
End Sub
Private Sub TextBox2_AfterUpdate()
Call change2
End Sub
Private Sub TextBox3_AfterUpdate()
Call change3
End Sub
Private Sub TextBox4_AfterUpdate()
Call change4
End Sub
Private Sub TextBox5_AfterUpdate()
Call change5
End Sub
Private Sub TextBox6_AfterUpdate()
Call change6
End Sub
Private Sub TextBox7_AfterUpdate()
Call change7
End Sub
