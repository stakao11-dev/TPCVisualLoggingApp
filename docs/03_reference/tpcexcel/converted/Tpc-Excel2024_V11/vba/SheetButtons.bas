Attribute VB_Name = "SheetButtons"
Option Explicit
Option Private Module
' 「ﾛｷﾞﾝｸﾞﾃﾞｰﾀ」シートのボタン(フォームコントロール)から呼ばれる手続き (V11, 2026/11)
' - V10 までは Sheet1.CommandButtonN_Click (Public) だったが、マクロの一覧(Alt+F8)に出て
'   ボタンを使わずに実行できたため、Option Private Module を付けたこのモジュールに移した。
'   ボタンの「マクロの登録」からは呼べる(登録画面の一覧には出ないので、名前は手で入力する)。
' - フォームコントロールのボタンは、無効(灰色)でも押すと登録したマクロが動く。
'   そのため、各手続きの先頭でボタンが有効かを確かめる。
' - 解析の計算(Module1/2/11/21)は TPCVisualLoggingApp の基準なので変えない。

'「解析方法選択」ボタン
Public Sub SelectAnalysis_Click()
    If Not Sheets(SHEETNAME1).CommandButton1.Enabled Then Exit Sub
    Call retain_data
    Call chg_sys
    Call load_retain_data
End Sub

'「ﾛｷﾞﾝｸﾞﾃﾞｰﾀ読み込み」ボタン
Public Sub LoadLoggingData_Click()
    Dim fname As String
    If Not Sheets(SHEETNAME1).CommandButton2.Enabled Then Exit Sub
    Application.ScreenUpdating = False
    fname = LoadCsvFile(SHEETNAME1, "A3:B" & ENDADD1, "ﾛｷﾞﾝｸﾞﾃﾞｰﾀﾌｧｲﾙを開く", 2)
    If fname <> "" Then
        Call RemoveHeaderRows
        Worksheets(SHEETNAME1).Range("G4").Value = fname
    End If
    Application.ScreenUpdating = True
End Sub

' CSV の先頭にある説明行を取り除き、データを上に詰める (V11, 2026/11)
' - 新しいセッティング PC の CSV は、1 行目にデータ列の説明行が付く
'   (例: 機械位置[TASK0_AX1] , 機械位置[TASK0_AX2])。
' - LoadCsvFile(Module11)はその行もそのまま A3:B3 に取り込み、解析でエラーになる。
'   Module11 は TPCVisualLoggingApp の基準なので変えず、読み込んだ後でここで取り除く。
' - A 列か B 列に、空でも数値でもない値がある行を説明行とみなす(先頭から HEADER_MAX 行まで)。
' - LoadCsvFile は説明行も 1 行と数えるので、データが上限(ENDROW 行)ちょうどのファイルでは最後の行が入らない。
Public Sub RemoveHeaderRows()
    Const HEADER_MAX As Long = 5
    Dim dataArea As Range, skipRows As Long, keepRows As Long
    Set dataArea = Worksheets(SHEETNAME1).Range("A3:B" & ENDADD1)
    Do While skipRows < HEADER_MAX
        If Not IsHeaderRow(dataArea.Rows(skipRows + 1)) Then Exit Do
        skipRows = skipRows + 1
    Loop
    If skipRows = 0 Then Exit Sub
    keepRows = dataArea.Rows.Count - skipRows
    dataArea.Resize(keepRows).Value = dataArea.Offset(skipRows).Resize(keepRows).Value
    dataArea.Rows(keepRows + 1).Resize(skipRows).ClearContents
End Sub

Private Function IsHeaderRow(ByVal rowRange As Range) As Boolean
    Dim cellItem As Range
    For Each cellItem In rowRange.Cells
        If Not IsEmpty(cellItem.Value) Then
            If Not IsNumeric(cellItem.Value) Then IsHeaderRow = True
        End If
    Next cellItem
End Function

'「解析実行」ボタン
Public Sub RunAnalysis_Click()
    Dim i As Integer
    If Not Sheets(SHEETNAME1).CommandButton3.Enabled Then Exit Sub
    ' V10 までは ActiveSheet のセルを見ていた。ほかのシートを開いた状態でも誤らないよう、ﾛｷﾞﾝｸﾞﾃﾞｰﾀのシートを見る
    If ((IsEmpty(Worksheets(SHEETNAME1).Cells(3, 1).Value)) Or _
        (IsEmpty(Worksheets(SHEETNAME1).Cells(3, 2).Value))) Then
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


