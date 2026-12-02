using System;
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

// MapArt mounts the entire r25 casting on the game's indexed visual transform.
// Cancel the parent's immediate step until the trailing edge has passed the socket.
[DisallowMultipleComponent, DefaultExecutionOrder(200)]
public sealed class RotorExitMotion : MonoBehaviour
{
    public const float TurnSeconds = .165f;
    const float ExitMargin = .015f;
    readonly Queue<CircleCollider2D> departures = new Queue<CircleCollider2D>();
    RotateReflector owner;
    BallController ball;
    Quaternion rest;
    Vector2 halfSize;
    float elapsed;
    bool turning;

    internal void Bind(RotateReflector reflector)
    {
        owner = reflector;
        rest = transform.localRotation;
        var centre = (Vector2)owner.transform.position;
        halfSize = owner.GetComponent<Collider2D>().bounds.extents;
        foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.name.StartsWith("SocketLip", StringComparison.Ordinal)) continue;
            Bounds bounds = renderer.bounds;
            halfSize = Vector2.Max(halfSize, (Vector2)bounds.max - centre);
            halfSize = Vector2.Max(halfSize, centre - (Vector2)bounds.min);
        }
        Subscribe();
    }

    void Subscribe()
    {
        owner.TravellerReflected += QueueTurn;
        owner.PoseRestored += ResetMotion;
    }
    void OnEnable() { if (owner) Subscribe(); }
    void OnDisable()
    {
        if (!owner) return;
        owner.TravellerReflected -= QueueTurn;
        owner.PoseRestored -= ResetMotion;
        ResetMotion();
    }
    void ResetMotion()
    {
        departures.Clear();
        turning = false;
        elapsed = 0f;
        transform.localRotation = rest;
    }

    void QueueTurn(CircleCollider2D traveller)
    {
        departures.Enqueue(traveller);
        if (!ball && traveller) ball = traveller.GetComponent<BallController>();
        ApplyPose();
    }

    bool OccupiesMouth(CircleCollider2D traveller)
    {
        if (!traveller || !traveller.isActiveAndEnabled) return false;
        var bounds = traveller.bounds;
        Vector2 centre = owner.transform.position;
        Vector2 reach = halfSize + (Vector2)bounds.extents + Vector2.one * ExitMargin;
        // Physics and interpolated rendering can be a frame apart.
        Vector2 drawn = (Vector2)traveller.transform.TransformPoint(traveller.offset) - centre;
        Vector2 simulated = (Vector2)bounds.center - centre;
        return (Mathf.Abs(drawn.x) <= reach.x && Mathf.Abs(drawn.y) <= reach.y) ||
               (Mathf.Abs(simulated.x) <= reach.x && Mathf.Abs(simulated.y) <= reach.y);
    }

    void LateUpdate()
    {
        if ((!turning && departures.Count == 0) || (ball && ball.IsMotionPaused)) return;
        foreach (var traveller in departures)
            if (OccupiesMouth(traveller)) return;

        if (!turning)
        {
            departures.Dequeue();
            turning = true;
            elapsed = 0f;
        }
        elapsed = Mathf.Min(TurnSeconds, elapsed + Time.deltaTime);
        if (elapsed >= TurnSeconds) turning = false;
        ApplyPose();
    }

    void ApplyPose()
    {
        float counterTurn = 90f * departures.Count;
        if (turning)
        {
            float t = elapsed / TurnSeconds;
            // Seat the heavy casting with one short return from a two-degree overshoot.
            float offset = t < .8f ? Mathf.SmoothStep(90f, -2f, t / .8f)
                                   : Mathf.SmoothStep(-2f, 0f, (t - .8f) / .2f);
            counterTurn += offset;
        }
        transform.localRotation = Quaternion.AngleAxis(counterTurn, Vector3.forward) * rest;
    }
}
