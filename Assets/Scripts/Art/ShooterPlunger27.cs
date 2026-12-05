using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

[DefaultExecutionOrder(180)]
public sealed class ShooterPlunger27 : MonoBehaviour
{
    public Transform[] pads;
    public Renderer[] faces;
    const float Stroke = .108f;
    const float Extension = .072f;
    const float ReleaseDistance = .35f;
    readonly Vector3[] rest = new Vector3[3];
    readonly Vector3[] travel = new Vector3[3];
    readonly Vector2[] normals = new Vector2[3];
    readonly float[] faceDistances = new float[3];
    BallController ball;
    ShootingBlockObject owner;
    float radius, releaseOrigin;
    int active = -1, impactFrame = -1;
    public float Compression { get; private set; }
    public int ContactCount { get; private set; }

    void Start()
    {
        owner = GetComponentInParent<ShootingBlockObject>();
        if (!owner) { enabled = false; return; }
        for (int i=0; i<pads.Length; i++)
        {
            Vector2 n = ((Vector2)(faces[i].bounds.center - owner.transform.position)).normalized;
            normals[i] = n;
            Vector3 axis = pads[i].parent.InverseTransformVector(n);
            rest[i] = pads[i].localPosition + axis * Extension;
            travel[i] = -axis * Stroke;
            var bounds = faces[i].bounds;
            faceDistances[i] = Vector2.Dot(n, bounds.center-owner.transform.position) + Extension
                               + Mathf.Abs(n.x)*bounds.extents.x + Mathf.Abs(n.y)*bounds.extents.y;
            pads[i].localPosition = rest[i];
        }
        BindBall();
    }
    void BindBall()
    {
        ball = FindFirstObjectByType<BallController>();
        if (!ball) return;
        radius = ball.GetComponent<CircleCollider2D>().bounds.extents.x;
        ball.TurnedAtContact += OnTurn;
    }
    void OnDestroy() { if (ball) ball.TurnedAtContact -= OnTurn; }
    void OnTurn(GridObject surface, Vector2Int incoming, Vector2Int outgoing)
    {
        if (surface != owner || outgoing != -incoming) return;
        for (int i=0; i<normals.Length; i++)
            if (Vector2.Dot(-incoming, normals[i]) > .95f)
            {
                active = i;
                impactFrame = Time.frameCount;
                releaseOrigin = Vector2.Dot(normals[i], (Vector2)(ball.transform.position-owner.transform.position));
                ShooterImpactPose27.Align(ball,owner.transform.position,normals[i],faceDistances[i]-Stroke+radius);
                ContactCount++;
                break;
            }
    }
    void LateUpdate()
    {
        if (!ball) { BindBall(); if (!ball) return; }
        Vector2 delta = ball.transform.position-owner.transform.position;
        if (!ball.IsRunning || ball.IsDying) active = -1;
        Compression = 0f;
        for (int i=0; i<pads.Length; i++)
        {
            float distance = Vector2.Dot(delta, normals[i]);
            float amount = 0f;
            if (active == i)
            {
                float progress = (distance-releaseOrigin)/ReleaseDistance;
                amount = Time.frameCount == impactFrame ? 1f : 1f-Mathf.SmoothStep(0f,1f,progress);
                if (progress >= 1f && Time.frameCount != impactFrame) active = -1;
            }
            else if (ball.IsRunning && !ball.IsDying && distance>0f &&
                     Mathf.Abs(delta.x*normals[i].y-delta.y*normals[i].x)<.32f &&
                     Vector2.Dot(ball.InteractionDirection,normals[i]) < -.95f)
                amount = Mathf.Clamp01((radius + faceDistances[i] - distance)/Stroke);
            pads[i].localPosition = rest[i] + travel[i]*amount;
            Compression = Mathf.Max(Compression, amount);
        }
    }
}
