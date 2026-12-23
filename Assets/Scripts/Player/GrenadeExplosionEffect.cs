using UnityEngine;

public sealed class GrenadeExplosionEffect : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private float radius;
    private float age;

    public void Play(float blastRadius)
    {
        radius = blastRadius;
        spriteRenderer = GetComponent<SpriteRenderer>();
        transform.localScale = Vector3.one * 0.25f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 0.28f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.25f, radius * 2f, t);
        if (spriteRenderer)
        {
            Color color = spriteRenderer.color;
            color.a = 0.9f * (1f - t);
            spriteRenderer.color = color;
        }
        if (age >= 0.28f)
            Destroy(gameObject);
    }
}
