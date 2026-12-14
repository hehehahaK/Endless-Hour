// Level 5 uses its own sword controller with the shared transform-facing controls.
// The inherited Start only enables player persistence in LV6 scenes.
public class Atreus5 : Atreus6PlayerSuperclassa
{
    public float level5Recovery = 0.35f;
    public float level5AttackInterval = 0.65f;
    public float level5JumpVelocity = 8f;
    public float damageHitStopDuration = 0.10f;
    public float damageShakeAmount = 0.16f;
    protected override float RecoveryDuration { get { return level5Recovery; } }
    protected override float AttackInterval { get { return level5AttackInterval; } }
    protected override bool UseFrameDamageWindow { get { return true; } }

    public override void TakeDamage(int damage)
    {
        float healthBefore = health;
        base.TakeDamage(damage);
        // Ignored hits leave health unchanged. A lethal hit already respawned
        // the player, so it must not freeze a newly reset encounter.
        if (health < healthBefore)
            HitStop6.Execute(damageHitStopDuration, damageShakeAmount);
    }

    public override void CancelCombat()
    {
        base.CancelCombat();
        HitStop6.CancelFor(gameObject);
    }

    public override void Start()
    {
        jumpHeight = level5JumpVelocity;
        base.Start();
        ConfigureHealthHUD();
    }

    private void ConfigureHealthHUD()
    {
        if (healthBarUI == null) return;
        UnityEngine.Canvas canvas = healthBarUI.GetComponentInParent<UnityEngine.Canvas>();
        if (canvas == null) return;
        var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new UnityEngine.Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }
        // The Healthbar behaviour lives on the Canvas in the existing prefab.
        // Its fill image identifies the actual movable health panel.
        var panel = healthBarUI.healthbarfill != null
            ? healthBarUI.healthbarfill.transform.parent as UnityEngine.RectTransform
            : healthBarUI.transform as UnityEngine.RectTransform;
        if (panel == null || panel == canvas.transform) return;
        panel.localScale = UnityEngine.Vector3.one;
        panel.anchorMin = panel.anchorMax = new UnityEngine.Vector2(0f, 1f);
        panel.pivot = new UnityEngine.Vector2(0f, 1f);
        panel.anchoredPosition = new UnityEngine.Vector2(24f, -64f);
        panel.sizeDelta = new UnityEngine.Vector2(368f, 156f);
        foreach (var image in panel.GetComponentsInChildren<UnityEngine.UI.Image>())
        {
            var rect = image.rectTransform;
            if (rect == panel) continue;
            rect.anchorMin = rect.anchorMax = rect.pivot = new UnityEngine.Vector2(0.5f, 0.5f);
            rect.anchoredPosition = UnityEngine.Vector2.zero;
            rect.localScale = UnityEngine.Vector3.one;
            image.raycastTarget = false;
        }
    }
}
