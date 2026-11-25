using UnityEngine;

internal sealed class BreakableWallVisual
{
    private readonly Transform[] stages;
    private int displayed = -1;

    private BreakableWallVisual(Transform[] stages)
    {
        this.stages = stages;
    }

    internal static BreakableWallVisual Bind(Transform model)
    {
        var stages = new[] { model.Find("Durability_1"), model.Find("Durability_2"), model.Find("Durability_3") };
        foreach (Transform stage in stages)
            if (!stage) return null;

        foreach (Transform part in model) part.gameObject.SetActive(false);
        return new BreakableWallVisual(stages);
    }

    internal void Show(int remainingHits)
    {
        int next = Mathf.Clamp(remainingHits, 0, stages.Length);
        if (next == displayed) return;
        if (displayed > 0) stages[displayed - 1].gameObject.SetActive(false);
        if (next > 0) stages[next - 1].gameObject.SetActive(true);
        displayed = next;
    }
}
