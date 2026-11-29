using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Balão com o nome e o efeito de um coringa quando o mouse passa por cima do ícone
// (no toque: ao encostar o dedo). Usado no ranking. Um balão só, compartilhado, criado no Canvas.
public class JokerTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
{
    private const float Width = 150f;

    private static RectTransform balloon;
    private static TextMeshProUGUI balloonText;
    private static Image balloonFrame;
    private static JokerTooltip owner;

    private JokerDef def;

    // Liga o balão num ícone (o ícone passa a receber o mouse).
    public static void Attach(RectTransform icon, JokerDef def)
    {
        var img = icon.GetComponent<Image>();
        if (img != null) img.raycastTarget = true;
        icon.gameObject.AddComponent<JokerTooltip>().def = def;
    }

    public void OnPointerEnter(PointerEventData e) => Show();
    public void OnPointerDown(PointerEventData e) => Show();
    public void OnPointerExit(PointerEventData e) { if (owner == this) Hide(); }
    private void OnDisable() { if (owner == this) Hide(); }

    private void Show()
    {
        var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        if (canvas == null || def == null) return;
        if (balloon == null) Build(canvas.transform);
        owner = this;
        balloon.SetAsLastSibling();
        balloon.gameObject.SetActive(true);
        balloonFrame.color = def.color;
        balloonText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(def.color)}><b>{def.Name}</b></color>\n{def.Desc}";
        float h = balloonText.GetPreferredValues(balloonText.text, Width - 10f, 0f).y + 10f;
        balloon.sizeDelta = new Vector2(Width, h);

        // Acima do ícone (abaixo, se não couber), sem sair da tela.
        var icon = (RectTransform)transform;
        var root = (RectTransform)canvas.transform;
        Vector3 world = icon.TransformPoint(icon.rect.center);
        Vector2 local = root.InverseTransformPoint(world);
        Vector2 half = root.rect.size / 2f;
        float y = local.y + icon.rect.height / 2f + 6f + h / 2f;
        if (y + h / 2f > half.y) y = local.y - icon.rect.height / 2f - 6f - h / 2f;
        float x = Mathf.Clamp(local.x, -half.x + Width / 2f + 4f, half.x - Width / 2f - 4f);
        balloon.anchoredPosition = new Vector2(x, y);
    }

    // Debug (ponte): call JokerTooltip.DebugShowFirst → abre o balão do 1º ícone visível
    public static string DebugShowFirst()
    {
        foreach (var t in Object.FindObjectsByType<JokerTooltip>(FindObjectsInactive.Exclude))
            if (t.isActiveAndEnabled) { t.Show(); return "shown " + t.def.Name; }
        return "none";
    }

    private static void Hide()
    {
        owner = null;
        if (balloon != null) balloon.gameObject.SetActive(false);
    }

    private static void Build(Transform canvas)
    {
        balloon = UIFactory.Rect("JokerTooltip", canvas);
        balloon.anchorMin = balloon.anchorMax = new Vector2(0.5f, 0.5f);
        balloon.pivot = new Vector2(0.5f, 0.5f);
        balloonFrame = UIFactory.Image("Frame", balloon, Color.white);
        balloonFrame.rectTransform.Stretch();
        balloonFrame.raycastTarget = false;
        var face = UIFactory.Image("Face", balloon, new Color(0.07f, 0.05f, 0.12f, 0.97f));
        face.rectTransform.Stretch(2f);
        face.raycastTarget = false;
        balloonText = UIFactory.Text("Text", balloon, "", 8f, Color.white, TextAlignmentOptions.Center).NoLoc();
        balloonText.textWrappingMode = TextWrappingModes.Normal;
        balloonText.lineSpacing = 4f;
        balloonText.raycastTarget = false;
        var fit = balloonText.GetComponent<TextFit>();
        if (fit != null) Object.Destroy(fit);
        balloonText.rectTransform.Stretch(5f);
        balloon.gameObject.SetActive(false);
    }
}
