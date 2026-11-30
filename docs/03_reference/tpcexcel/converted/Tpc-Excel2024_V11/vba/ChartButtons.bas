Attribute VB_Name = "ChartButtons"
Option Explicit
Option Private Module
' グラフのシートのボタンを作って並べる (V11, 2026/11)
' - V10 までは UserForm1 で位置と大きさを決め打ちしていたため、Office 2024 では
'   文字が折り返されて切れ、ボタンがグラフの内容の上に重なっていた。
' - 幅は文字数とフォントの大きさから決める(全角 1 文字 = フォントの大きさの約 1.1 倍)。
' - 位置はグラフのシートの大きさ(ChartArea)から決める。
'     操作ボタン(印刷・表示設定変更・設定項目変更): 左上に横に並べる(円全体は縦に並べる)
'     シートを移るボタン: 右下の隅に、右に寄せて並べる
' - 描画領域(PlotArea)は解析のモジュール(Module2/11/21)が決めるので、ここでは触らない。

Private Const BTN_HEIGHT As Double = 24    'ボタンの高さ
Private Const BTN_GAP As Double = 6        'ボタンの間隔
Private Const EDGE As Double = 6           'グラフのシートの端からの余白

' items は Array(文字1, マクロ1, 文字2, マクロ2, ...)。並べたい順に書く
Public Sub PlaceChartButtons(ByVal sh As Object, ByVal topItems As Variant, ByVal bottomItems As Variant, _
                             Optional ByVal topVertical As Boolean = False)
    Dim btns As Collection, b As Object
    Dim posLeft As Double, posTop As Double, w As Double, total As Double

    ' 操作ボタン: 左上から
    Set btns = AddButtons(sh, topItems)
    posLeft = EDGE: posTop = EDGE
    w = 0
    For Each b In btns
        If b.width > w Then w = b.width
    Next b
    For Each b In btns
        If topVertical Then b.width = w   '縦に並べるときは幅をそろえる
        b.Left = posLeft: b.top = posTop
        If topVertical Then
            posTop = posTop + BTN_HEIGHT + BTN_GAP
        Else
            posLeft = posLeft + b.width + BTN_GAP
        End If
    Next b

    ' シートを移るボタン: 右下の隅に右寄せ
    Set btns = AddButtons(sh, bottomItems)
    total = 0
    For Each b In btns
        total = total + b.width + BTN_GAP
    Next b
    posLeft = sh.ChartArea.width - EDGE - (total - BTN_GAP)
    posTop = sh.ChartArea.Height - EDGE - BTN_HEIGHT
    For Each b In btns
        b.Left = posLeft: b.top = posTop
        posLeft = posLeft + b.width + BTN_GAP
    Next b
End Sub

Private Function AddButtons(ByVal sh As Object, ByVal items As Variant) As Collection
    Dim i As Long, b As Object
    Set AddButtons = New Collection
    For i = LBound(items) To UBound(items) Step 2
        Set b = sh.Buttons.Add(0, 0, 60, BTN_HEIGHT)
        b.OnAction = items(i + 1)
        b.Characters.Text = items(i)
        b.Placement = xlFreeFloating
        b.width = FitWidth(items(i), b.Font.Size)
        b.Height = BTN_HEIGHT
        AddButtons.Add b
    Next i
End Function

' 全角はフォントの大きさの約 1.1 倍、半角はその半分。左右の余白を足す
Private Function FitWidth(ByVal s As String, ByVal fontSize As Double) As Double
    FitWidth = LenB(StrConv(s, vbFromUnicode)) * fontSize * 0.55 + fontSize * 1.5
End Function


