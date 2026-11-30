Attribute VB_Name = "CFormButton"
Attribute VB_Base = "0{FCFB3D2A-A0FA-1068-A738-08002B3371B5}"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = True
Attribute VB_TemplateDerived = False
Attribute VB_Customizable = False

' フォームコントロールのボタンをActiveXのCommandButtonと同じ感覚(.Enabled)で扱うためのラッパー
' ActiveXがMicrosoft 365で既定無効化されたため置換 (2026/11)
Private m_btn As Object

Public Sub Init(btn As Object)
    Set m_btn = btn
End Sub

Public Property Get Enabled() As Boolean
    Enabled = m_btn.Enabled
End Property

Public Property Let Enabled(ByVal v As Boolean)
    m_btn.Enabled = v
    If v Then
        m_btn.Font.ColorIndex = xlAutomatic
    Else
        m_btn.Font.ColorIndex = 16   '無効時は灰色表示
    End If
End Property

