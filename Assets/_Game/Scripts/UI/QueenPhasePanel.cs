using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Painel no canto INFERIOR DIREITO durante a luta com a Dama: mostra o que a dama da fase atual
// ganha (o "buff" de forma resumida). Desliza para dentro a cada troca de fase e fica até ela cair.
public class QueenPhasePanel : MonoBehaviour
{
    private const float W = 178f, H = 52f;

    private GameManager gm;
    private RectTransform rt;
    private CanvasGroup group;
    private Image frame;
    private TextMeshProUGUI symbol, header, buff, detail;
    private BossController boss;
    private Coroutine slide;

    public static QueenPhasePanel Create(Transform parent, GameManager gm)
    {
        var root = UIFactory.Rect("QueenPhase", parent);
        var p = root.gameObject.AddComponent<QueenPhasePanel>();
        p.gm = gm;
        p.rt = root;
        p.group = root.gameObject.AddComponent<CanvasGroup>();
        p.group.alpha = 0f;
        p.group.blocksRaycasts = false;

        p.frame = UIFactory.Image("Frame", root, Color.white);
        p.frame.rectTransform.Stretch();
        var face = UIFactory.Image("Face", root, new Color(0.07f, 0.05f, 0.12f, 0.92f));
        face.rectTransform.Stretch(2f);

        p.symbol = UIFactory.Text("Symbol", root, "", 28f, Color.white, TextAlignmentOptions.Center).NoLoc();
        p.symbol.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(34f, 40f));
        p.header = UIFactory.Text("Header", root, "", 7f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Left).NoLoc();
        p.header.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -5f), new Vector2(W - 50f, 10f));
        p.buff = UIFactory.Text("Buff", root, "", 11f, Color.white, TextAlignmentOptions.Left).NoLoc();
        p.buff.fontStyle = FontStyles.Bold;
        p.buff.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -16f), new Vector2(W - 50f, 14f));
        p.detail = UIFactory.Text("Detail", root, "", 7f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.TopLeft).NoLoc();
        p.detail.textWrappingMode = TextWrappingModes.Normal;
        var fit = p.detail.GetComponent<TextFit>();
        if (fit != null) Destroy(fit);
        p.detail.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -31f), new Vector2(W - 50f, 18f));

        gm.OnBossSpawned += p.Bind;
        p.Place(false);
        return p;
    }

    // Canto inferior direito; com os botões de toque (PULO/DASH ali), sobe para cima deles.
    private void Place(bool shown)
    {
        float y = VirtualInput.Active ? 184f : 10f;
        float x = shown ? -10f : W + 20f;
        rt.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(x, y), new Vector2(W, H));
    }

    private void Bind(BossController b)
    {
        if (b == null || b.Data.SuitMode != BossSuitMode.Phases) return;
        boss = b;
        b.OnPhaseStarted += Show;
        b.OnDefeated += Hide;
        Show(b.Suit);
    }

    private void Update()
    {
        // Chefe sumiu (retry, menu, fim da luta): esconde.
        if (group.alpha > 0f && (boss == null || boss.IsDead || gm.State == GameManager.GameState.Title || gm.State == GameManager.GameState.GameOver))
            Hide();
    }

    private void Show(Suit s)
    {
        if (boss == null) return;
        Color c = SuitInfo.GetColor(s);
        frame.color = c;
        symbol.text = SuitInfo.Symbol(s);
        symbol.color = c;
        header.text = Loc.T("QUEEN") + " " + SuitInfo.Symbol(s) + $"  {boss.Phase + 1}/{boss.PhaseCount}";
        buff.text = Buff(s);
        buff.color = Color.Lerp(c, Color.white, 0.35f);
        detail.text = Detail(s);
        if (slide != null) StopCoroutine(slide);
        slide = StartCoroutine(SlideIn());
    }

    private void Hide()
    {
        if (slide != null) StopCoroutine(slide);
        group.alpha = 0f;
        Place(false);
        if (boss != null) { boss.OnPhaseStarted -= Show; boss.OnDefeated -= Hide; }
        boss = null;
    }

    private IEnumerator SlideIn()
    {
        float y = VirtualInput.Active ? 184f : 10f;
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.35f, 3f);
            group.alpha = k;
            rt.anchoredPosition = new Vector2(Mathf.Lerp(W + 20f, -10f, k), y);
            yield return null;
        }
        group.alpha = 1f;
        rt.anchoredPosition = new Vector2(-10f, y);
        // Pisca a moldura 3x para chamar atenção
        for (int i = 0; i < 3; i++)
        {
            frame.color = Color.white;
            yield return new WaitForSecondsRealtime(0.08f);
            frame.color = SuitInfo.GetColor(boss != null ? boss.Suit : Suit.Clubs);
            yield return new WaitForSecondsRealtime(0.12f);
        }
    }

    // Resumo do buff (abstrato) e o detalhe numa linha curta.
    private static string Buff(Suit s) => s switch
    {
        Suit.Spades => Loc.Pick("SPEED ▲", "VELOCIDADE ▲", "VELOCIDAD ▲", "VITESSE ▲", "TEMPO ▲", "VELOCITÀ ▲"),
        Suit.Hearts => Loc.Pick("SELF-HEAL +" + BossController.QueenHeartsHeal, "CURA +" + BossController.QueenHeartsHeal,
                                "CURA +" + BossController.QueenHeartsHeal, "SOIN +" + BossController.QueenHeartsHeal,
                                "HEILUNG +" + BossController.QueenHeartsHeal, "CURA +" + BossController.QueenHeartsHeal),
        Suit.Diamonds => Loc.Pick("SHUFFLE", "EMBARALHA", "BARAJA", "MÉLANGE", "MISCHEN", "MESCOLA") + $" {BossController.QueenDiamondsShuffle:0}s",
        _ => Loc.Pick("PROJECTILES +", "PROJÉTEIS +", "PROYECTILES +", "PROJECTILES +", "GESCHOSSE +", "PROIETTILI +") + BossController.QueenClubsExtra,
    };

    private static string Detail(Suit s) => s switch
    {
        Suit.Spades => Loc.Pick("Moves and attacks faster", "Anda e ataca mais rápido", "Se mueve y ataca más rápido",
                                "Bouge et attaque plus vite", "Bewegt sich und greift schneller an", "Si muove e attacca più veloce"),
        Suit.Hearts => Loc.Pick("Throws with 0 damage heal her", "Cartas com 0 de dano curam ela", "Cartas con 0 de daño la curan",
                                "Les cartes à 0 dégât la soignent", "Würfe mit 0 Schaden heilen sie", "Le carte con 0 danni la curano"),
        Suit.Diamonds => Loc.Pick("Her number changes (watch the ring)", "O número dela muda (veja o anel)", "Su número cambia (mira el anillo)",
                                  "Son nombre change (regarde l'anneau)", "Ihre Zahl wechselt (achte auf den Ring)", "Il suo numero cambia (guarda l'anello)"),
        _ => Loc.Pick("Every attack has 1 more projectile", "Todo ataque tem 1 projétil a mais", "Cada ataque tiene 1 proyectil más",
                      "Chaque attaque a 1 projectile de plus", "Jeder Angriff hat 1 Geschoss mehr", "Ogni attacco ha 1 proiettile in più"),
    };
}
