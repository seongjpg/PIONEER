using System.Linq;
using Pioneer.Art;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

internal sealed class FunctionModelFeedback
{
    private static readonly int PortalPhase = Shader.PropertyToID("_Phase");
    private static readonly int PortalRhythm = Shader.PropertyToID("_Rhythm");
    private const float PortalPeriod = 4f;
    private const float PortalTravel = .022f;
    private MeshRenderer portalSurface;
    private Vector3 portalRestPosition;
    private float portalPhaseOffset;
    private MaterialPropertyBlock portalProperties;
    private Transform star;
    private SpriteRenderer collectionState;
    private Animation pump;
    private Renderer[] buttons;
    private BallController ball;

    internal static FunctionModelFeedback Bind(GridObject owner, Transform model)
    {
        if (owner is PortalObject && model.Find("Lens") is Transform lens)
        {
            var camera = Camera.main;
            if (camera) camera.depthTextureMode |= DepthTextureMode.Depth;
            var surface = lens.GetComponentInChildren<MeshRenderer>();
            var material = surface ? surface.sharedMaterial : null;
            if (material && material.HasProperty(PortalPhase) && material.HasProperty(PortalRhythm))
            {
                return new FunctionModelFeedback
                {
                    portalSurface = surface,
                    portalRestPosition = surface.transform.localPosition,
                    portalPhaseOffset = (material.GetFloat(PortalRhythm) - 1f) * .21f,
                    portalProperties = new MaterialPropertyBlock()
                };
            }
        }
        if (owner is RotateReflector rotor && model.Find("Rotor"))
            model.gameObject.AddComponent<RotorExitMotion>().Bind(rotor);
        var contact = model.Find("ContactButtons");
        if (owner is ShootingBlockObject && contact)
        {
            var feedback = model.gameObject.AddComponent<ShooterPlunger27>();
            var plungers = contact.GetComponentsInChildren<Transform>(true);
            feedback.pads = Enumerable.Range(0, 3).Select(i => plungers.Single(t => t.name == "Pump" + i)).ToArray();
            feedback.faces = feedback.pads.Select(p => (Renderer)p.GetComponentsInChildren<MeshRenderer>(true)
                .Single(r => r.name.StartsWith("PressFace"))).ToArray();
        }
        var flow = model.Find("FunctionWindAnimation");
        if (flow)
        {
            var motion = flow.gameObject.AddComponent<FunctionWind1111>();
            motion.cellsPerSecond = 2.5f;
            motion.strokes = flow.GetComponentsInChildren<LineRenderer>(true).OrderBy(line => line.name).ToArray();
            motion.dust = flow.GetComponentInChildren<ParticleSystem>(true);
            motion.Sample(0);
        }
        var star = model.Find("FunctionStarCollection");
        if (star) return new FunctionModelFeedback { star = star, collectionState = owner.GetComponentInChildren<SpriteRenderer>(true) };
        var body = model.Find("FunctionPumpButtons");
        if (!body) return null;
        var parts = body.GetComponentsInChildren<Transform>(true);
        var faces = new Renderer[3];
        for (int i = 0; i < faces.Length; i++)
        {
            var pad = parts.First(part => part.name == "Pump" + i);
            faces[i] = pad.GetComponentsInChildren<Renderer>(true).First(part => part.name.StartsWith("PressFace"));
        }
        return new FunctionModelFeedback { pump = body.GetComponentInChildren<Animation>(true), buttons = faces };
    }

    internal void Refresh()
    {
        if (portalSurface)
        {
            float phase = Mathf.Repeat(Time.time / PortalPeriod + portalPhaseOffset, 1f);
            float height = PortalTravel * Mathf.Sin(phase * (2f * Mathf.PI));
            portalSurface.transform.localPosition = portalRestPosition + Vector3.up * height;
            portalSurface.GetPropertyBlock(portalProperties);
            portalProperties.SetFloat(PortalPhase, phase);
            portalSurface.SetPropertyBlock(portalProperties);
        }
        if (star && collectionState && star.gameObject.activeSelf != collectionState.enabled)
            star.gameObject.SetActive(collectionState.enabled);
    }

    internal void PressButton()
    {
        if (!pump) return;
        if (!ball) ball = Object.FindFirstObjectByType<BallController>();
        if (!ball) return;
        Vector2 centre = pump.GetComponentInParent<GridObject>().transform.position;
        Vector2 approach = ((Vector2)ball.transform.position - centre).normalized;
        int best = -1;
        float threshold = .7f;
        for (int i = 0; i < buttons.Length; i++)
        {
            Vector2 normal = ((Vector2)buttons[i].bounds.center - centre).normalized;
            float match = Vector2.Dot(approach, normal);
            if (match < threshold) continue;
            threshold = match;
            best = i;
        }
        if (best < 0) return;
        string clip = "Press" + best;
        pump.Stop();
        pump.Rewind(clip);
        pump.Play(clip);
    }
}
