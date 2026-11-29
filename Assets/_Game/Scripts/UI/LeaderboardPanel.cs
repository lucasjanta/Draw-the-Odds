using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Painel do ranking global (top 10). Cada linha: posição, o aldeão (chapéu + roupa), nome, pontos, tempo,
// cartas, críticos, mortes e os coringas usados. Tocar numa linha mostra os status completos da run.
// Embaixo: "SEU RECORDE" (melhor run do jogador neste modo, com a posição). Dois usos:
//  - fim do jogo (vitória): mostra a run do jogador e, se ela entra no top 10, pede o nome e envia;
//  - menu principal (botão RANKING): só mostra a lista.
public class LeaderboardPanel : MonoBehaviour
{
    private static readonly float[] ColumnX = { 12f, 58f, 176f, 232f, 280f, 326f, 372f, 422f };
    private static readonly string[] Headers = { "#", "NAME", "SCORE", "TIME", "CARDS", "CRITS", "DEATHS", "JOKERS" };
    private const int Columns = 7;           // colunas de texto (a última, JOKERS, são ícones)
    private const int BestRow = LeaderboardClient.Size + 1;
    private Image[] portraits;
    private RectTransform[] jokerSlots;
    private LeaderboardClient.Entry[] rowEntries;
    private static readonly Color Highlight = new Color32(0xFF, 0xD4, 0x47, 0xFF);

    private TextMeshProUGUI title, runLine, status;
    private TextMeshProUGUI[,] cells;
    private GameObject nameRow;
    private TMP_InputField nameInput;
    private Button submitButton;
    private LeaderboardClient.Entry run;     // run do jogador (null = só visualizar)
    private string highlightName;
    // Aba/modo: 0 EASY, 1 NORMAL, 2 HARDCORE (= Difficulty), 3 ENDLESS (modo infinito).
    private const int EndlessTab = 3;
    private int mode = (int)Difficulty.Normal;
    private bool IsEndless => mode == EndlessTab;
    private string ModeId => IsEndless ? LeaderboardClient.EndlessId : LeaderboardClient.ModeId((Difficulty)mode);
    private GameObject tabs;                 // abas EASY / NORMAL / HARDCORE / ENDLESS (só no menu)
    private readonly Button[] tabButtons = new Button[4];

    public static LeaderboardPanel Create(Transform parent, string closeLabel, Action onClose)
    {
        var panel = UIFactory.MenuPanel("Leaderboard", parent, new Vector2(600f, 296f));
        var p = panel.gameObject.AddComponent<LeaderboardPanel>();
        Transform t = panel.transform;

        p.title = UIFactory.Text("Title", t, "TOP 10", 16f, UIFactory.Gold, TextAlignmentOptions.Center);
        p.title.fontStyle = FontStyles.Bold;
        p.title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(580f, 20f));

        p.runLine = UIFactory.Text("Run", t, "", 9f, Color.white, TextAlignmentOptions.Center).NoLoc();
        p.runLine.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(580f, 14f));

        // Linha do nome: campo de texto + botão de enviar
        var row = UIFactory.Rect("NameRow", t).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(300f, 18f));
        p.nameRow = row.gameObject;
        p.nameInput = BuildInput(row);
        p.nameInput.GetComponent<RectTransform>().Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(190f, 18f));
        p.submitButton = UIFactory.Button("Submit", row, "SUBMIT", new Vector2(100f, 18f), p.SubmitClicked, 10f);
        p.submitButton.GetComponent<RectTransform>().Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(100f, 18f));

        // Abas de modo (só aparecem no menu; na vitória o ranking é o do modo jogado)
        var tabRow = UIFactory.Rect("Tabs", t).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(402f, 18f));
        p.tabs = tabRow.gameObject;
        string[] tabNames = { "EASY", "NORMAL", "HARDCORE", "ENDLESS" };
        for (int i = 0; i < 4; i++)
        {
            int tab = i;
            var b = UIFactory.Button("Tab" + i, tabRow, tabNames[i], new Vector2(96f, 18f), () => p.SwitchMode(tab), 9f);
            b.GetComponent<RectTransform>().Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * 102f, 0f), new Vector2(96f, 18f));
            p.tabButtons[i] = b;
        }

        p.status = UIFactory.Text("Status", t, "", 7f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        p.status.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(580f, 18f));

        // Tabela: cabeçalho + 10 linhas + "SEU RECORDE"
        p.cells = new TextMeshProUGUI[BestRow + 1, Columns];
        p.portraits = new Image[BestRow + 1];
        p.jokerSlots = new RectTransform[BestRow + 1];
        p.rowEntries = new LeaderboardClient.Entry[BestRow + 1];
        var headJokers = UIFactory.Text("HeadJokers", t, Headers[Columns], 8f, new Color(0.6f, 0.6f, 0.8f));
        headJokers.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ColumnX[Columns], -80f), new Vector2(140f, 12f));
        for (int r = 0; r <= BestRow; r++)
        {
            float y = r == BestRow ? -251f : -80f - r * 15f;
            if (r > 0)
            {
                // Linha inteira clicável: mostra os status completos da run no rodapé
                int rowIndex = r;
                var hit = UIFactory.Image("Row" + r, t, r == BestRow ? new Color(1f, 0.83f, 0.28f, 0.14f) : new Color(1f, 1f, 1f, r % 2 == 0 ? 0.05f : 0f));
                hit.raycastTarget = true;
                hit.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, y + 1f), new Vector2(576f, 14f));
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => p.ShowDetails(rowIndex));
                var portrait = UIFactory.Image("Portrait", t, Color.white);
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                portrait.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, y + 3f), new Vector2(22f, 17f));
                portrait.enabled = false;
                p.portraits[r] = portrait;
                p.jokerSlots[r] = UIFactory.Rect("Jokers" + r, t).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ColumnX[Columns], y), new Vector2(160f, 12f));
            }
            for (int c = 0; c < Columns; c++)
            {
                Color color = r == 0 ? new Color(0.6f, 0.6f, 0.8f) : Color.white;
                var cell = UIFactory.Text($"Cell{r}_{c}", t, r == 0 ? Headers[c] : "", 8f, color);
                if (r > 0) cell.NoLoc(); // nomes dos jogadores ficam como foram digitados
                cell.raycastTarget = false;
                cell.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ColumnX[c], y), new Vector2(c == 1 ? 112f : 60f, 12f));
                p.cells[r, c] = cell;
            }
        }

        var close = UIFactory.Button("Close", t, closeLabel, new Vector2(140f, 20f), onClose, 11f);
        close.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(140f, 20f));

        panel.gameObject.SetActive(false);
        return p;
    }

    // Campo de texto do TMP montado em código (fundo + área com máscara + placeholder + texto).
    private static TMP_InputField BuildInput(Transform parent)
    {
        var back = UIFactory.Image("NameInput", parent, new Color(0f, 0f, 0f, 0.6f));
        back.raycastTarget = true;
        var area = UIFactory.Rect("TextArea", back.transform).Stretch(3f);
        area.gameObject.AddComponent<RectMask2D>();
        var placeholder = UIFactory.Text("Placeholder", area, "TYPE YOUR NAME", 10f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.MidlineLeft);
        placeholder.rectTransform.Stretch();
        var text = UIFactory.Text("Text", area, "", 10f, Color.white, TextAlignmentOptions.MidlineLeft).NoLoc();
        text.rectTransform.Stretch();

        var input = back.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = back;
        input.characterLimit = 14;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = UIFactory.Gold;
        input.customCaretColor = true;
        input.caretWidth = 2;
        return input;
    }

    // run = null: só mostra o ranking (com abas de modo). mode = qual ranking mostrar/enviar.
    public void Show(LeaderboardClient.Entry playerRun, Difficulty mode = Difficulty.Normal) => Open(playerRun, (int)mode);

    // Fim de uma partida do modo infinito (pontos = chefes vencidos; o tempo desempata).
    public void ShowEndless(LeaderboardClient.Entry playerRun) => Open(playerRun, EndlessTab);

    private void Open(LeaderboardClient.Entry playerRun, int mode)
    {
        run = playerRun;
        this.mode = mode;
        tabs.SetActive(run == null);
        RefreshTabs();
        highlightName = LeaderboardClient.SavedName;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        nameRow.SetActive(false);
        runLine.text = run == null ? "" : RunLine(run);
        status.text = "LOADING...";
        title.text = "TOP 10";
        FillRows();
        cells[0, 2].text = IsEndless ? "BOSSES" : "SCORE";
        StartCoroutine(LeaderboardClient.FetchTop(ModeId, AfterFetch));
    }

    private void SwitchMode(int tab)
    {
        if (run != null || tab == mode) return;
        mode = tab;
        RefreshTabs();
        status.text = "LOADING...";
        cells[0, 2].text = IsEndless ? "BOSSES" : "SCORE";
        StartCoroutine(LeaderboardClient.FetchTop(ModeId, AfterFetch));
    }

    // Aba do modo atual fica dourada (as outras normais).
    private void RefreshTabs()
    {
        for (int i = 0; i < tabButtons.Length; i++)
        {
            var label = tabButtons[i].transform.Find("Label").GetComponent<TextMeshProUGUI>();
            label.color = i == mode ? Highlight : new Color(1f, 1f, 1f, 0.55f);
        }
    }

    // Título da lista: GLOBAL (servidor), LOCAL (OFFLINE) (servidor fora do ar) ou só LOCAL
    // (portal que não permite servidores externos, ex.: GamePix: o ranking é só deste navegador).
    private string ListTitle => (LeaderboardClient.Online ? "TOP 10 - GLOBAL"
        : Portal.AllowExternalRequests ? "TOP 10 - LOCAL (OFFLINE)" : "TOP 10 - LOCAL") + " - " + ModeTitle;

    private string ModeTitle => IsEndless ? "ENDLESS" : mode == (int)Difficulty.Easy ? "EASY" : mode == (int)Difficulty.Hardcore ? "HARDCORE" : "NORMAL";

    public void Hide() => gameObject.SetActive(false);

    private void AfterFetch()
    {
        if (LeaderboardClient.Mode != ModeId) return; // resposta de outra aba (atrasada)
        title.text = ListTitle;
        FillRows();
        if (run == null)
        {
            status.text = LeaderboardClient.Entries.Count == 0 ? "NO RUNS YET. BE THE FIRST!" : Loc.T("TAP A ROW TO SEE THE RUN");
            return;
        }

        int rank = LeaderboardClient.RankFor(run.score);
        if (rank > 0)
        {
            status.text = Loc.Pick($"<color=#FFD447>YOU MADE THE TOP 10 (#{rank})!</color> TYPE YOUR NAME AND PRESS SUBMIT.",
                $"<color=#FFD447>VOCÊ ENTROU NO TOP 10 (#{rank})!</color> DIGITE SEU NOME E APERTE ENVIAR.",
                $"<color=#FFD447>¡ENTRASTE EN EL TOP 10 (#{rank})!</color> ESCRIBE TU NOMBRE Y PULSA ENVIAR.",
                $"<color=#FFD447>TU ES DANS LE TOP 10 (#{rank}) !</color> TAPE TON NOM ET APPUIE SUR ENVOYER.",
                $"<color=#FFD447>DU BIST IN DEN TOP 10 (#{rank})!</color> NAMEN EINGEBEN UND SENDEN DRÜCKEN.",
                $"<color=#FFD447>SEI NELLA TOP 10 (#{rank})!</color> SCRIVI IL TUO NOME E PREMI INVIA.");
            nameRow.SetActive(true);
            submitButton.interactable = true;
            nameInput.text = LeaderboardClient.SavedName;
            nameInput.ActivateInputField();
        }
        else status.text = "NOT IN THE TOP 10 THIS TIME. LESS TIME, FEWER CARDS, MORE CRITS!";
    }

    private void SubmitClicked()
    {
        if (run == null) return;
        string nick = LeaderboardClient.CleanName(nameInput.text);
        if (!LeaderboardClient.IsNameOk(nick)) { status.text = "<color=#FF5A5A>INVALID NAME (2-14 LETTERS/NUMBERS)</color>"; return; }
        submitButton.interactable = false;
        status.text = "SENDING...";
        StartCoroutine(LeaderboardClient.Submit(nick, run, ModeId, (ok, error) =>
        {
            highlightName = nick;
            nameRow.SetActive(!ok && error == "INVALID NAME");
            submitButton.interactable = true;
            status.text = ok ? "<color=#3CC86E>SAVED!</color>" : $"<color=#FF5A5A>{error}</color>";
            title.text = ListTitle;
            FillRows();
        }));
    }

    private void FillRows()
    {
        var list = LeaderboardClient.Entries;
        for (int r = 1; r <= BestRow; r++)
        {
            LeaderboardClient.Entry e;
            if (r == BestRow) e = LeaderboardClient.Best;
            else e = r - 1 < list.Count ? list[r - 1] : null;
            rowEntries[r] = e;
            string rank = r == BestRow ? (e != null && e.rank > 0 ? "#" + e.rank : "") : r.ToString();
            string[] values = e == null
                ? new[] { r == BestRow ? "" : rank, r == BestRow ? Loc.T("YOUR BEST") + ": -" : "-", "", "", "", "", "" }
                : new[]
                {
                    rank, r == BestRow ? $"{Loc.T("YOUR BEST")}: {e.name}" : e.name,
                    IsEndless ? (e.score / LeaderboardClient.EndlessPerBoss).ToString() : e.score.ToString(),
                    FormatTime(e.time_sec), e.cards_thrown.ToString(), e.criticals.ToString(), e.deaths.ToString(),
                };
            bool mine = e != null && !string.IsNullOrEmpty(highlightName) &&
                        string.Equals(e.name, highlightName, StringComparison.OrdinalIgnoreCase);
            for (int c = 0; c < Columns; c++)
            {
                cells[r, c].text = values[c];
                cells[r, c].color = mine || r == BestRow ? Highlight : (e == null ? new Color(1f, 1f, 1f, 0.3f) : Color.white);
            }

            // Aldeão da run (chapéu + roupa) e os coringas
            var config = GameManager.Instance != null ? GameManager.Instance.Config : null;
            var portrait = portraits[r];
            Sprite sprite = null;
            if (e != null && config != null && !string.IsNullOrEmpty(e.outfit))
            {
                Wardrobe.Parse(e.outfit, out int hat, out int outfit, out _);
                sprite = VillagerPalette.Portrait(config, hat, outfit);
            }
            portrait.sprite = sprite;
            portrait.enabled = sprite != null;

            var slot = jokerSlots[r];
            for (int i = slot.childCount - 1; i >= 0; i--) Destroy(slot.GetChild(i).gameObject);
            if (e == null) continue;
            var jokers = e.JokerList();
            for (int k = 0; k < jokers.Count; k++)
            {
                var def = JokerCatalog.Get(jokers[k]);
                var icon = JokerIcon.Create(slot, def, 12f);
                icon.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(k * 14f, 0f), new Vector2(12f, 12f));
                JokerTooltip.Attach(icon, def); // mouse em cima = balão com o efeito
            }
        }
    }

    // Tocar numa linha: status completos daquela run no rodapé (com os nomes dos coringas).
    private void ShowDetails(int row)
    {
        var e = rowEntries[row];
        if (e == null) return;
        string W(string en) => Loc.T(en);
        var names = new List<string>();
        foreach (var j in e.JokerList()) names.Add(JokerCatalog.Get(j).Name);
        string line = $"<color=#FFD447>{e.name}</color>   {W("TIME")} {FormatTime(e.time_sec)}   {W("CARDS")} {e.cards_thrown}   {W("CRITS")} {e.criticals}" +
                      $"   {W("FUSES")} {e.fusions}   {W("DMG")} {e.damage_taken}   {W("DEATHS")} {e.deaths}";
        if (e.bosses > 0) line += $"   {W("BOSSES")} {e.bosses}";
        if (names.Count > 0) line += "\n<color=#B57CFF>" + string.Join(" · ", names) + "</color>";
        status.text = line;
    }

    public static string FormatTime(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    // "SUA PARTIDA  PONTOS 1234  TEMPO 3:21 ..." no idioma atual (palavras vêm do dicionário do Loc).
    private string RunLine(LeaderboardClient.Entry r)
    {
        string W(string en) => Loc.T(en);
        string head = IsEndless
            ? $"<color=#FFD447>{W("BOSSES")} {r.score / LeaderboardClient.EndlessPerBoss}</color>"
            : $"<color=#FFD447>{W("SCORE")} {r.score}</color>";
        string line = $"{W("YOUR RUN")}   {head}   {W("TIME")} {FormatTime(r.time_sec)}   {W("CARDS")} {r.cards_thrown}   {W("CRITS")} {r.criticals}";
        if (!IsEndless) line += $"   {W("FUSES")} {r.fusions}   {W("DMG")} {r.damage_taken}   {W("DEATHS")} {r.deaths}";
        return line;
    }
}
