using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class ThrownGrenade : MonoBehaviour
{
    private Vector2 start, target;
    private float flightSeconds, radius;
    private int damage;
    private Sprite explosionSprite;
    private SpriteRenderer spriteRenderer;

    public void Initialize(
        Vector2 startPoint,
        Vector2 targetPoint,
        float flightDuration,
        float blastRadius,
        int blastDamage,
        Sprite grenadeArt,
        Sprite blastArt)
    {
        start = startPoint;
        target = targetPoint;
        flightSeconds = flightDuration;
        radius = blastRadius;
        damage = blastDamage;
        explosionSprite = blastArt;
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.sprite = grenadeArt;
        StartCoroutine(ThrowAndExplode());
    }

    private IEnumerator ThrowAndExplode()
    {
        float elapsed = 0f;
        const float arcHeight = 1.15f;
        while (elapsed < flightSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightSeconds);
            Vector2 position = Vector2.Lerp(start, target, t);
            position.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
            transform.position = position;
            transform.Rotate(0f, 0f, 720f * Time.deltaTime);

            if (t > 0.72f)
            {
                float blink = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 22f));
                spriteRenderer.color = new Color(1f, blink, blink, 1f);
            }
            yield return null;
        }

        transform.position = target;
        DamageEnemies();
        SpawnExplosionVisual();
        Destroy(gameObject);
    }

    private void DamageEnemies()
    {
        var hitEnemies = new HashSet<EnemyHealth>();
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(target, radius))
        {
            if (!hit)
                continue;
            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy && hitEnemies.Add(enemy))
                enemy.TakeDamage(damage);
        }
    }

    private void SpawnExplosionVisual()
    {
        if (!explosionSprite)
            return;

        var effect = new GameObject("Grenade Explosion");
        effect.transform.position = target;
        var renderer = effect.AddComponent<SpriteRenderer>();
        renderer.sprite = explosionSprite;
        renderer.color = new Color(1f, 0.5f, 0.12f, 0.9f);
        renderer.sortingOrder = 30;
        effect.AddComponent<GrenadeExplosionEffect>().Play(radius);
    }
}
