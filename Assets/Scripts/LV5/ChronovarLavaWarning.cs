using UnityEngine;

public class ChronovarLavaWarning : MonoBehaviour
{
    private static Material sharedMaterial;
    private Chronovar owner;

    public static ChronovarLavaWarning Create(Chronovar encounterOwner, Vector2 position, float radius)
    {
        GameObject warning = new GameObject("Lava Warning");
        warning.transform.position = position;
        ChronovarLavaWarning marker = warning.AddComponent<ChronovarLavaWarning>();
        marker.owner = encounterOwner;
        LineRenderer line = warning.AddComponent<LineRenderer>();
        if (sharedMaterial == null) sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        line.sharedMaterial = sharedMaterial;
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 40;
        line.startWidth = 0.12f;
        line.endWidth = 0.12f;
        line.startColor = new Color(1f, 0.16f, 0.02f, 0.9f);
        line.endColor = new Color(1f, 0.8f, 0.05f, 0.9f);
        line.sortingOrder = 50;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = Mathf.PI * 2f * i / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
        }
        if (encounterOwner != null) encounterOwner.RegisterHazard(warning);
        return marker;
    }

    public void Remove()
    {
        if (owner != null) owner.UnregisterHazard(gameObject);
        Destroy(gameObject);
    }
}
