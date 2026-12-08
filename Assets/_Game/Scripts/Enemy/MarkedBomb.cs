using UnityEngine;
using UnityEngine.Rendering.Universal;

// Carta Marcada do Rei (29/11): uma carta-bomba que voa até um andar, "acende o pavio" e explode.
// Visual em camadas (no estilo dos orbes de poder):
//  - disco de perigo em DEGRADÊ (forte na borda, fraco no meio) que vai do laranja ao vermelho escuro;
//  - anel de contagem que fecha até a borda da explosão (quando encosta, explode);
//  - borda vermelha piscando cada vez mais rápido;
//  - a carta treme, avermelha e solta faíscas de pavio; brilho e LUZ 2D vermelha pulsando no cenário.
// Quem decide o dano é o BossController (ele chama Explode() e testa a distância do jogador).
public class MarkedBomb : MonoBehaviour
{
    public static readonly Color Hot = new Color32(0xFF, 0xE8, 0x7A, 0xFF);   // amarelo quase branco
    public static readonly Color Mid = new Color32(0xFF, 0x7A, 0x1F, 0xFF);   // laranja
    public static readonly Color Deep = new Color32(0xD8, 0x1C, 0x2C, 0xFF);  // vermelho
    public static readonly Color Dark = new Color32(0x4A, 0x06, 0x12, 0xFF);  // vinho quase preto

    private const float FlightTime = 0.4f;

    private SpriteRenderer card, cardGlow, disc, edge, countdown;
    private Light2D glowLight;
    private Vector2 start, target;
    private float radius, fuse, t, sparkTimer;
    private bool exploded, defused;
    private float afterTime; // depois da explosão: só a luz apagando

    public Vector2 Position => target;

    public static MarkedBomb Create(Sprite cardBack, Vector3 from, Vector2 target, float radius, float fuse)
    {
        var go = new GameObject("MarkedBomb");
        go.transform.position = target;
        var b = go.AddComponent<MarkedBomb>();
        b.start = from;
        b.target = target;
        b.radius = radius;
        b.fuse = Mathf.Max(FlightTime + 0.2f, fuse);

        // Disco e bordas ficam no chão (na frente das plataformas, atrás de personagens)
        b.disc = Fx.MakeSprite("DangerDisc", Fx.DangerDisc, target, new Color(Mid.r, Mid.g, Mid.b, 0f), 8, go.transform);
        b.disc.transform.localScale = Vector3.one * radius * 2f / Fx.DangerDisc.bounds.size.x;
        b.edge = Fx.MakeSprite("DangerEdge", Fx.SoftRing, target, new Color(Deep.r, Deep.g, Deep.b, 0f), 9, go.transform);
        b.edge.transform.localScale = Vector3.one * radius; // Ring tem 2 u de largura
        b.countdown = Fx.MakeSprite("Countdown", Fx.SoftRing, target, new Color(Hot.r, Hot.g, Hot.b, 0f), 9, go.transform);

        // Carta (com brilho atrás) voando do chefe
        b.cardGlow = Fx.MakeSprite("CardGlow", Fx.OrbGlow, from, new Color(Mid.r, Mid.g, Mid.b, 0.6f), 69);
        b.cardGlow.transform.SetParent(go.transform, true);
        b.card = Fx.MakeSprite("MarkedCard", cardBack, from, new Color(1f, 0.7f, 0.55f), 70);
        b.card.transform.SetParent(go.transform, true);
        b.card.transform.localScale = Vector3.one * 0.3f;

        b.glowLight = go.AddComponent<Light2D>();
        b.glowLight.lightType = Light2D.LightType.Point;
        b.glowLight.color = Deep;
        b.glowLight.pointLightInnerRadius = radius * 0.3f;
        b.glowLight.pointLightOuterRadius = radius * 1.8f;
        b.glowLight.falloffIntensity = 0.7f;
        b.glowLight.intensity = 0f;
        return b;
    }

    private void Update()
    {
        t += Time.deltaTime;
        if (exploded) { FadeLight(); return; }
        if (defused) { Defusing(); return; }

        float k = Mathf.Clamp01(t / fuse);           // 0 → 1 até explodir
        float blinkRate = Mathf.Lerp(4f, 14f, k * k);
        float blink = 0.5f + 0.5f * Mathf.Sin(t * blinkRate * Mathf.PI * 2f);

        // Carta: voa girando, depois fica no lugar tremendo cada vez mais
        Vector2 cardPos;
        if (t < FlightTime)
        {
            float f = t / FlightTime;
            cardPos = Vector2.Lerp(start, target, f) + Vector2.up * Mathf.Sin(f * Mathf.PI) * 2f;
            card.transform.rotation = Quaternion.Euler(0f, 0f, f * 720f);
        }
        else
        {
            float shake = Mathf.Lerp(0.02f, 0.14f, k);
            cardPos = target + new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake));
            card.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-6f, 6f) * k);
        }
        card.transform.position = cardPos;
        // Dourada → vermelha, com um "pisca" branco no fim (vai estourar)
        Color tint = Color.Lerp(new Color(1f, 0.7f, 0.55f), new Color(1f, 0.25f, 0.22f), k);
        if (k > 0.75f && blink > 0.7f) tint = Color.white;
        card.color = tint;
        card.transform.localScale = Vector3.one * 0.3f * (1f + 0.12f * k * blink);

        cardGlow.transform.position = cardPos;
        cardGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.1f, k) * (0.9f + 0.2f * blink);
        cardGlow.color = WithAlpha(Color.Lerp(Mid, Deep, k), Mathf.Lerp(0.45f, 0.85f, k));

        // Zona só aparece quando a carta chega perto do chão
        float zoneIn = Mathf.Clamp01((t - FlightTime * 0.5f) / 0.25f);
        Color discColor = Color.Lerp(Mid, Deep, k);
        disc.color = WithAlpha(discColor, Mathf.Lerp(0.45f, 0.85f, k) * (0.8f + 0.2f * blink) * zoneIn);
        disc.transform.localScale = Vector3.one * radius * 2f / Fx.DangerDisc.bounds.size.x * (1f + 0.03f * blink);
        edge.color = WithAlpha(Color.Lerp(Mid, Deep, k), (0.55f + 0.45f * blink) * zoneIn);

        // Anel de contagem: começa largo e fecha até a borda da explosão
        float cw = Mathf.Lerp(radius * 1.9f, radius, Mathf.Clamp01((t - FlightTime * 0.5f) / (fuse - FlightTime * 0.5f)));
        countdown.transform.localScale = Vector3.one * cw;
        countdown.color = WithAlpha(Color.Lerp(Hot, Mid, k), 0.85f * zoneIn);

        glowLight.intensity = Mathf.Lerp(0.3f, 1.6f, k) * (0.6f + 0.4f * blink) * zoneIn;

        // Faíscas de pavio saindo da carta
        sparkTimer -= Time.deltaTime;
        if (sparkTimer <= 0f && t > FlightTime)
        {
            sparkTimer = Mathf.Lerp(0.09f, 0.03f, k);
            var s = Fx.MakeSprite("Fuse", Fx.Pixel, (Vector3)cardPos + Vector3.up * 0.8f, Hot, 72);
            s.transform.localScale = Vector3.one * Random.Range(1f, 2.5f) / 16f;
            s.gameObject.AddComponent<TrailEmber>().Init(Random.Range(0.3f, 0.5f), Hot, WithAlpha(Deep, 0f),
                new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(2f, 4.5f)));
        }
    }

    // Estouro: clarão em degradê (branco → laranja → vermelho), duas ondas, brasas e fumaça.
    public void Explode()
    {
        if (exploded || defused) return;
        exploded = true;
        afterTime = 0f;
        Vector3 p = target;
        if (card != null) Destroy(card.gameObject);
        if (cardGlow != null) Destroy(cardGlow.gameObject);
        Destroy(disc.gameObject);
        Destroy(edge.gameObject);
        Destroy(countdown.gameObject);

        // Clarão: três discos de brilho que crescem e somem (cores do quente ao escuro, de dentro para fora)
        Glow(p, Dark, radius * 2.6f, 0.6f, 148);
        Glow(p, Deep, radius * 2.1f, 0.45f, 149);
        Glow(p, Hot, radius * 1.4f, 0.28f, 151);
        // Clarão instantâneo do tamanho da área (some encolhendo) — marca bem onde pegou
        var flash = Fx.MakeSprite("BoomFlash", Fx.DangerDisc, p, WithAlpha(Hot, 0.9f), 150);
        flash.transform.localScale = Vector3.one * radius * 2.2f / Fx.DangerDisc.bounds.size.x;
        flash.gameObject.AddComponent<TrailEmber>().Init(0.22f, WithAlpha(Color.white, 0.95f), WithAlpha(Deep, 0f), Vector2.zero);
        var ring = Fx.MakeSprite("BoomRing", Fx.SoftRing, p, Hot, 152);
        ring.gameObject.AddComponent<ShockRing>().Init(radius * 2.8f, 0.32f, 1f);
        var ground = Fx.MakeSprite("BoomGround", Fx.SoftRing, p + Vector3.down * 0.6f, Deep, 147);
        ground.gameObject.AddComponent<ShockRing>().Init(radius * 3.4f, 0.45f);

        // Brasas (amarelo → vinho) espalhando
        for (int i = 0; i < 16; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            var e = Fx.MakeSprite("Ember", Fx.Pixel, p, Hot, 150);
            e.transform.localScale = Vector3.one * Random.Range(1.5f, 3.5f) / 16f;
            e.gameObject.AddComponent<TrailEmber>().Init(Random.Range(0.35f, 0.65f), Hot, WithAlpha(Dark, 0f),
                dir * Random.Range(5f, 11f) + Vector2.up * 2f);
        }
        // Fumaça escura subindo devagar
        for (int i = 0; i < 6; i++)
        {
            var s = Fx.MakeSprite("Smoke", Fx.OrbGlow, p + (Vector3)(Random.insideUnitCircle * radius * 0.5f), WithAlpha(Dark, 0.7f), 146);
            s.transform.localScale = Vector3.one * Random.Range(0.35f, 0.6f);
            s.gameObject.AddComponent<TrailEmber>().Init(Random.Range(0.6f, 0.9f), WithAlpha(Dark, 0.7f), new Color(0.1f, 0.05f, 0.08f, 0f),
                new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(1.2f, 2.2f)));
        }
        glowLight.color = Mid;
        glowLight.pointLightOuterRadius = radius * 3f;
        glowLight.intensity = 3f;
    }

    // O chefe morreu / trocou de fase: a bomba apaga sem explodir.
    public void Defuse()
    {
        if (exploded || defused) return;
        defused = true;
        afterTime = 0f;
        if (card != null) Fx.Burst(card.transform.position, Mid, 6, 3f, 0.2f);
    }

    private void Defusing()
    {
        afterTime += Time.deltaTime;
        float a = 1f - afterTime / 0.25f;
        if (a <= 0f) { Destroy(gameObject); return; }
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>()) sr.color = WithAlpha(sr.color, sr.color.a * a);
        glowLight.intensity *= a;
    }

    private void FadeLight()
    {
        afterTime += Time.deltaTime;
        float k = afterTime / 0.35f;
        glowLight.intensity = Mathf.Lerp(3f, 0f, k);
        if (k >= 1f) Destroy(gameObject);
    }

    // Disco de brilho (degradê radial) que cresce e some. OrbGlow tem 4 u de largura; o ShockRing
    // supõe 2 u, então o tamanho final dele é 2× maxWidth (por isso o "diâmetro / 2").
    private static void Glow(Vector3 p, Color c, float diameter, float duration, int order)
    {
        var g = Fx.MakeSprite("BoomGlow", Fx.OrbGlow, p, c, order);
        g.gameObject.AddComponent<ShockRing>().Init(diameter, duration, 1f);
    }

    private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
}
