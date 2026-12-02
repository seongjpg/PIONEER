using UnityEngine;

namespace Pioneer.Art
{
    public sealed class FunctionWind1111 : MonoBehaviour
    {
        public const float Duration = 1.6f;
        const float HalfCell = .465f;
        const float OpenLength = HalfCell * 2f;
        const float PatternLength = 12f;
        const int GrainCount = 72;

        public float cellsPerSecond;
        public ParticleSystem dust;
        public LineRenderer[] strokes;

        static readonly float[] Span = { .48f, .32f, .25f };
        static readonly float[] StrokePhase = { .14f, .48f, .83f };
        static readonly Color32[] Tints = {
            new Color32(224, 216, 195, 191), new Color32(169, 157, 143, 199),
            new Color32(211, 206, 191, 179), new Color32(155, 151, 137, 188)
        };

        struct Grain
        {
            public float offset, height, depth, size, angle;
            public Color32 tint;
        }

        static readonly Grain[] Grains = CreateGrains();
        readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[GrainCount];
        double epoch;

        static Grain[] CreateGrains()
        {
            var list = new Grain[GrainCount];
            var random = new System.Random(17112);
            for (int i = 0; i < list.Length; i++)
            {
                float Unit() => (float)random.NextDouble();
                list[i] = new Grain {
                    offset = (i + .12f + .76f * Unit()) * (PatternLength / GrainCount),
                    height = Mathf.Lerp(-.36f, .36f, Unit()), depth = Mathf.Lerp(-.36f, .36f, Unit()),
                    size = Mathf.Lerp(.040f, .059f, Unit()), angle = Unit() * 360f,
                    tint = Tints[random.Next(Tints.Length)]
                };
            }
            return list;
        }

        void OnEnable()
        {
            if (Application.isPlaying && dust) Sample(0f);
        }

        void LateUpdate()
        {
            if (dust) Draw(Time.timeAsDouble - epoch);
        }

        public void Sample(float seconds)
        {
            if (Application.isPlaying) epoch = Time.timeAsDouble - seconds;
            Draw(seconds);
        }

        void Draw(double seconds)
        {
            // Reduce the clock in double precision before projecting it into the tile.
            float travel = Mathf.Repeat((float)((seconds * cellsPerSecond) % PatternLength), PatternLength);
            if (travel < .000001f || PatternLength - travel < .000001f) travel = 0f;
            DrawStrokes(travel);
            DrawDust(travel);
        }

        static Vector3 Path(int i, float u)
        {
            // Same three spatial curves as the selected r16 wind.
            float a = Mathf.PI * u;
            float x = Mathf.Lerp(-HalfCell, HalfCell, u);
            if (i == 0)
                return new Vector3(x, .012f + .067f * Mathf.Sin(1.85f*a - .43f),
                                      -.016f + .112f * Mathf.Sin(1.55f*a - .63f) - .072f*u);
            if (i == 1)
                return new Vector3(x, .233f - .065f * Mathf.Sin(1.64f*a - .18f),
                                      .236f - .078f * Mathf.Cos(1.67f*a + .22f));
            return new Vector3(x, -.228f + .051f * Mathf.Sin(1.94f*a + .23f),
                                  -.228f + .078f * Mathf.Sin(1.55f*a - .72f));
        }

        void DrawStrokes(float travel)
        {
            const float spacing = 2f;
            for (int i = 0; i < strokes.Length; i++)
            {
                var line = strokes[i];
                float head = Mathf.Repeat(travel + StrokePhase[i] * spacing, spacing);
                float from = Mathf.Max(0f, head - Span[i]);
                float to = Mathf.Min(OpenLength, head);
                line.enabled = to - from > .001f;
                if (!line.enabled) continue;
                for (int k = 0; k < line.positionCount; k++)
                {
                    float distance = Mathf.Lerp(from, to, k / (float)(line.positionCount - 1));
                    line.SetPosition(k, Path(i, distance / OpenLength));
                }
            }
        }

        void DrawDust(float travel)
        {
            // One scaled clock owns both renderers, including after a seek or a pause.
            if (!dust.isPaused) { dust.Play(false); dust.Pause(false); }
            float lifetime = OpenLength / cellsPerSecond;
            int count = 0;
            for (int i = 0; i < Grains.Length; i++)
            {
                Grain grain = Grains[i];
                float distance = Mathf.Repeat(travel - grain.offset, PatternLength);
                if (distance >= OpenLength) continue;
                float u = distance / OpenLength;
                float drift = Mathf.Sin(Mathf.PI*u);
                var color = grain.tint;
                float edge = Mathf.Clamp01(Mathf.Min(u, 1f-u) / .105f);
                color.a = (byte)Mathf.RoundToInt(color.a * Mathf.SmoothStep(0f, 1f, edge));
                particles[count++] = new ParticleSystem.Particle {
                    position = new Vector3(distance-HalfCell, grain.height+.014f*drift,
                                           grain.depth + .018f*drift*Mathf.Cos(grain.angle*Mathf.Deg2Rad)),
                    velocity = Vector3.right * cellsPerSecond,
                    startLifetime = lifetime, remainingLifetime = lifetime*(1f-u),
                    randomSeed = (uint)(i+1), startSize = grain.size, rotation = grain.angle, startColor = color
                };
            }
            dust.SetParticles(particles, count);
        }
    }
}
