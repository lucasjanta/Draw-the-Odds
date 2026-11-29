using TMPro;
using UnityEngine;

// Carta arremessada pelo player: voa girando, com homing leve até o chefe.
[RequireComponent(typeof(Rigidbody2D))]
public class CardProjectile : MonoBehaviour
{
    private const float SpinSpeed = 900f;
    private const float Lifetime = 1.8f;

    private Card card;
    private Transform target;
    private float speed, homing, cone, age;
    private Rigidbody2D body;
    private Transform spin;
    private bool consumed;
    private SpriteRenderer sprite;
    private float trailTimer;
    private CardTrail trail;
    private Color backTint;

    // Fábrica: monta o objeto inteiro em código (sem prefab).
    public static CardProjectile Spawn(GameConfig config, Card card, Vector2 position, Vector2 direction, Transform target)
    {
        var go = new GameObject($"Card {card}");
        go.layer = LayerMask.NameToLayer("Projectile");
        go.transform.position = position;

        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.6f;

        var spin = new GameObject("Spin").transform;
        spin.SetParent(go.transform, false);
        // Visual: o VERSO da carta (card_back) a 1/4 da escala (58×80 px → ~0,9 × 1,25 unidade).
        // Girando rápido, a escala não inteira não aparece. O número não vai na carta: ele aparece no acerto.
        // Cor do verso escolhido na taverna.
        Color tint = CardBacks.Tint;
        var sr = Fx.MakeSprite("Sprite", config.CardBack != null ? config.CardBack : config.Blank(card.suit), position, tint, 60, spin);
        sr.transform.localScale = Vector3.one * 0.25f;

        var p = go.AddComponent<CardProjectile>();
        p.card = card;
        p.target = target;
        p.speed = config.CardSpeed;
        // No toque mirar com o dedo é menos preciso que com o mouse: a carta corrige mais a rota.
        bool touch = VirtualInput.Active;
        p.homing = config.CardHomingDegreesPerSecond * (touch ? config.TouchHomingMultiplier : 1f);
        p.cone = touch ? config.TouchHomingConeDegrees : config.CardHomingConeDegrees;
        p.body = body;
        p.spin = spin;
        p.sprite = sr;
        p.trail = CardBacks.Trail;
        p.backTint = tint;
        body.linearVelocity = direction.normalized * p.speed;
        return p;
    }

    private void Update()
    {
        spin.Rotate(0f, 0f, -SpinSpeed * Time.deltaTime);
        age += Time.deltaTime;
        UpdateTrail();
        if (age >= Lifetime)
        {
            Fx.Burst(transform.position, SuitInfo.GetColor(card.suit), 6, 4f, 0.2f);
            Destroy(gameObject);
        }
    }

    // Rastro: depende do verso escolhido na taverna (CardBacks.Trail).
    //  Classic = fantasmas + faíscas do naipe · Gold = purpurina dourada caindo · Emerald = hélice verde
    //  Fire = brasas subindo · Stars = estrelinhas que piscam · Smoke = fumaça escura · Bubbles = bolhas subindo
    private void UpdateTrail()
    {
        trailTimer -= Time.deltaTime;
        if (trailTimer > 0f) return;
        trailTimer = 0.03f;
        Vector2 dir = body.linearVelocity.sqrMagnitude > 0.01f ? body.linearVelocity.normalized : Vector2.right;
        Vector2 side = new Vector2(-dir.y, dir.x); // perpendicular ao voo

        switch (trail)
        {
            case CardTrail.Gold:
                Ghost(new Color(1f, 0.85f, 0.4f, 0.4f));
                for (int i = 0; i < 2; i++)
                {
                    Color c = Random.value < 0.3f ? Color.white : new Color(1f, Random.Range(0.75f, 0.9f), 0.3f);
                    Bit(Fx.Pixel, Jitter(0.35f), c, new Color(1f, 0.6f, 0.1f, 0f), Random.Range(2f, 3f), Random.Range(0.35f, 0.55f),
                        new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-2.2f, -1.2f)));
                }
                break;

            case CardTrail.Emerald:
                Ghost(new Color(0.5f, 1f, 0.7f, 0.35f));
                // Duas fitas que se cruzam (hélice) em volta do caminho da carta.
                float wave = Mathf.Sin(age * 28f) * 0.45f;
                Bit(Fx.Pixel, transform.position + (Vector3)(side * wave), new Color(0.6f, 1f, 0.7f), new Color(0.1f, 0.6f, 0.3f, 0f), 3f, 0.3f, Vector2.zero);
                Bit(Fx.Pixel, transform.position - (Vector3)(side * wave), new Color(0.3f, 0.9f, 0.5f), new Color(0.05f, 0.4f, 0.2f, 0f), 3f, 0.3f, Vector2.zero);
                break;

            case CardTrail.Fire:
                Ghost(new Color(1f, 0.5f, 0.4f, 0.35f));
                for (int i = 0; i < 2; i++)
                    Bit(Fx.Circle, Jitter(0.3f), new Color(1f, Random.Range(0.75f, 0.95f), 0.3f), new Color(0.8f, 0.1f, 0.05f, 0f),
                        Random.Range(2f, 3.5f), Random.Range(0.22f, 0.35f), new Vector2(0f, Random.Range(1.2f, 2.4f)) - dir * 0.6f);
                break;

            case CardTrail.Stars:
                Ghost(new Color(0.55f, 0.6f, 1f, 0.35f));
                if (Random.value < 0.6f)
                {
                    Vector3 pos = Jitter(0.5f);
                    Color c = Random.value < 0.5f ? Color.white : new Color(0.7f, 0.75f, 1f);
                    // estrelinha = cruz de 2 tracinhos que fica parada e some devagar
                    Bit(Fx.Pixel, pos, c, new Color(0.3f, 0.35f, 1f, 0f), 1f, 0.6f, Vector2.zero).transform.localScale = new Vector3(5f, 1f, 1f) / 16f;
                    Bit(Fx.Pixel, pos, c, new Color(0.3f, 0.35f, 1f, 0f), 1f, 0.6f, Vector2.zero).transform.localScale = new Vector3(1f, 5f, 1f) / 16f;
                }
                break;

            case CardTrail.Smoke:
                Ghost(new Color(0.35f, 0.3f, 0.45f, 0.5f));
                Bit(Fx.Circle, Jitter(0.2f), new Color(0.3f, 0.22f, 0.4f, 0.7f), new Color(0.05f, 0.03f, 0.08f, 0f),
                    Random.Range(4f, 6f), Random.Range(0.35f, 0.5f), new Vector2(Random.Range(-0.3f, 0.3f), 0.5f));
                if (Random.value < 0.3f)
                    Bit(Fx.Pixel, Jitter(0.3f), new Color(0.75f, 0.6f, 1f), new Color(0.4f, 0.2f, 0.6f, 0f), 2f, 0.3f, Random.insideUnitCircle);
                break;

            case CardTrail.Bubbles:
                Ghost(new Color(0.45f, 0.95f, 1f, 0.4f));
                if (Random.value < 0.55f)
                    Bit(Fx.Ring, Jitter(0.35f), new Color(0.75f, 1f, 1f, 0.9f), new Color(0.2f, 0.7f, 1f, 0f),
                        Random.Range(1.3f, 2.2f), Random.Range(0.45f, 0.7f), new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(1f, 1.8f)));
                Bit(Fx.Pixel, Jitter(0.15f), new Color(0.6f, 1f, 1f), new Color(0.1f, 0.5f, 0.9f, 0f), 2f, 0.2f, Vector2.zero);
                break;

            default: // Classic
                Ghost(new Color(backTint.r, backTint.g, backTint.b, 0.45f));
                Color suit = Color.Lerp(SuitInfo.GetColor(card.suit), Color.white, 0.3f);
                Bit(Fx.Pixel, Jitter(0.3f), Color.white, suit, Random.Range(2f, 4f), Random.Range(0.18f, 0.3f), Random.insideUnitCircle * 0.8f);
                break;
        }
    }

    private Vector3 Jitter(float radius) => transform.position + (Vector3)(Random.insideUnitCircle * radius);

    // Fantasma da carta que fica para trás e some.
    private void Ghost(Color color)
    {
        var ghost = Fx.MakeSprite("CardGhost", sprite.sprite, sprite.transform.position, color, 59);
        ghost.transform.rotation = sprite.transform.rotation;
        ghost.transform.localScale = sprite.transform.lossyScale;
        ghost.gameObject.AddComponent<TrailEmber>().Init(0.16f, color, new Color(color.r, color.g, color.b, 0f), Vector2.zero);
    }

    // Partícula do rastro. scale/16 = escala do sprite (Pixel: 2 = 2 px de arte; Circle/Ring têm 2 unidades: 4 = meia unidade).
    private static SpriteRenderer Bit(Sprite s, Vector3 pos, Color start, Color end, float scale, float life, Vector2 drift)
    {
        var bit = Fx.MakeSprite("CardTrail", s, pos, start, 58);
        bit.transform.localScale = Vector3.one * scale / 16f;
        bit.gameObject.AddComponent<TrailEmber>().Init(life, start, end, drift);
        return bit;
    }

    private void FixedUpdate()
    {
        if (target == null) return;
        // Homing leve: gira a velocidade um pouco em direção ao alvo a cada passo.
        Vector2 toTarget = (Vector2)target.position - body.position;
        Vector2 v = body.linearVelocity;
        float angle = Vector2.SignedAngle(v, toTarget);
        if (Mathf.Abs(angle) > cone) return; // jogou longe do chefe: sem ajuda
        float step = Mathf.Clamp(angle, -homing * Time.fixedDeltaTime, homing * Time.fixedDeltaTime);
        body.linearVelocity = Quaternion.Euler(0f, 0f, step) * v.normalized * speed;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (consumed) return;
        var boss = other.GetComponentInParent<BossController>();
        if (boss == null || boss.IsDead) return;
        consumed = true;
        boss.ReceiveCard(card, transform.position);
        Destroy(gameObject);
    }
}
