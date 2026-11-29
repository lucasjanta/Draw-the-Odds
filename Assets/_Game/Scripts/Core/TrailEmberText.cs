using TMPro;
using UnityEngine;

// Versão do TrailEmber para TEXTO no mundo (símbolos ♥ ♣ da aura da Dama): anda, encolhe e some.
public class TrailEmberText : MonoBehaviour
{
    private float life, t;
    private Vector2 drift;
    private Vector3 baseScale;
    private TextMeshPro tmp;
    private Color baseColor;

    public void Init(float life, Vector2 drift)
    {
        this.life = life;
        this.drift = drift;
        tmp = GetComponent<TextMeshPro>();
        baseColor = tmp != null ? tmp.color : Color.white;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        t += Time.deltaTime;
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        transform.position += (Vector3)(drift * Time.deltaTime);
        transform.localScale = baseScale * (1f - 0.5f * k);
        if (tmp != null) tmp.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - k * k));
    }
}
