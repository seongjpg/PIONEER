using UnityEngine;

// MapArt owns the visual instance and calls Show with the native collider's remaining hits.
internal sealed class BreakableWallVisual
{
    private readonly Transform[] stages;
    private readonly Animation burst;
    private int displayed = -1;

    private BreakableWallVisual(Transform[] stages, Animation burst)
    {
        this.stages = stages;
        this.burst = burst;
    }

    internal static BreakableWallVisual Bind(Transform model, int maximum)
    {
        var stages = new[] { model.Find("Durability_1"), model.Find("Durability_2"), model.Find("Durability_3") };
        foreach (var stage in stages)
            if (!stage) return null;
        var terminal = model.Find("FinalBurst");
        var burst = terminal ? terminal.GetComponent<Animation>() : null;
        if (burst)
        {
            // The same one-hit ring sits on an intact one-hit wall and on a
            // fractured three-hit wall. Select the source tile's initial capacity.
            string capacity = "Capacity" + Mathf.Clamp(maximum, 1, stages.Length);
            foreach (var stage in stages)
                foreach (Transform sourcePose in stage)
                    sourcePose.gameObject.SetActive(sourcePose.name == capacity);
        }
        foreach (Transform part in model) part.gameObject.SetActive(false);
        return new BreakableWallVisual(stages, burst);
    }

    private void ClearBurst()
    {
        burst.Stop();
        burst.clip.SampleAnimation(burst.gameObject, 0f);
        burst.gameObject.SetActive(false);
    }

    internal void Show(int remainingHits)
    {
        int next = Mathf.Clamp(remainingHits, 0, stages.Length);
        if (next == displayed)
        {
            if (burst && next == 0 && burst.gameObject.activeSelf && !burst.isPlaying) ClearBurst();
            return;
        }
        if (displayed > 0) stages[displayed - 1].gameObject.SetActive(false);
        if (next > 0)
        {
            if (burst && burst.gameObject.activeSelf) ClearBurst();
            stages[next - 1].gameObject.SetActive(true);
        }
        else if (burst && displayed > 0)
        {
            burst.gameObject.SetActive(true);
            burst.clip.SampleAnimation(burst.gameObject, 0f);
            burst.Play(burst.clip.name);
        }
        displayed = next;
    }
}
