using System;
using System.Collections;
using Pioneer.Objects;
using Pioneer.Templet;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TriggerPadVisual : MonoBehaviour
{
    private struct Side
    {
        public Renderer face;
        public Material[] dim, lit;
    }
    internal Transform Shell { get; private set; }
    private readonly Side[] sides = new Side[4];
    private Transform starModel;
    private Vector3 starOffset, starEuler;
    private MapTheme theme;
    private Trigger gate;
    private Collider2D starContact;
    private Transform star;
    private SpriteRenderer sprite;
    private bool originalSpriteHidden;
    private Trigger.Sides previous = (Trigger.Sides)(-1);

    internal static void Bind(Trigger gate, Transform shell, Transform starModel, Vector3 offset, Vector3 euler, MapTheme theme)
    {
        var view = shell.parent.gameObject.AddComponent<TriggerPadVisual>();
        view.gate = gate;
        view.Shell = shell;
        view.starModel = starModel;
        view.starOffset = offset;
        view.starEuler = euler;
        view.theme = theme;
        string[] names = { "West", "East", "North", "South" };
        var faces = shell.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < names.Length; i++)
        {
            string prefix = "NF_F18_DirectionArea" + names[i] + "_";
            var face = Array.Find(faces, f => f.name.StartsWith(prefix, StringComparison.Ordinal));
            var state = shell.parent.Find("NF_F18_State_" + names[i]);
            var litFace = Array.Find(state.GetComponentsInChildren<Renderer>(true), f => f.name.StartsWith(prefix, StringComparison.Ordinal));
            view.sides[i] = new Side { face = face, dim = theme ? Array.ConvertAll(face.sharedMaterials, theme.Resolve) : face.sharedMaterials,
                lit = theme ? Array.ConvertAll(litFace.sharedMaterials, theme.Resolve) : litFace.sharedMaterials };
        }
    }

    private IEnumerator Start()
    {
        // Allow Trigger.Start to instantiate its content regardless of either component's script order.
        yield return null;
        var content = gate.GetComponentInChildren<StarObject>(true);
        if (content && starModel)
        {
            starContact = content.GetComponent<Collider2D>();
            sprite = content.GetComponentInChildren<SpriteRenderer>(true);
            if (sprite) { originalSpriteHidden = sprite.forceRenderingOff; sprite.forceRenderingOff = true; }
            star = Instantiate(starModel, content.transform, false);
            star.localPosition += starOffset;
            star.localRotation = Quaternion.AngleAxis(starEuler.z, Vector3.forward) *
                                 Quaternion.Euler(starEuler.x, starEuler.y, 0) * star.localRotation;
            if (theme)
                foreach (var renderer in star.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, theme.Resolve);
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (star && starContact && star.gameObject.activeSelf != starContact.enabled)
            star.gameObject.SetActive(starContact.enabled);
        if (!gate || previous == gate.ActiveSides) return;
        previous = gate.ActiveSides;
        Shell.gameObject.SetActive(!gate.IsOpen);
        var illuminated = gate.ActiveSides | ~gate.RequiredSides;
        for (int i = 0; i < sides.Length; i++)
        {
            var side = sides[i];
            side.face.sharedMaterials = (illuminated & (Trigger.Sides)(1 << i)) != 0 ? side.lit : side.dim;
        }
    }

    private void OnDestroy()
    {
        if (star) { star.gameObject.SetActive(false); Destroy(star.gameObject); }
        if (sprite && !originalSpriteHidden) sprite.forceRenderingOff = false;
    }
}
