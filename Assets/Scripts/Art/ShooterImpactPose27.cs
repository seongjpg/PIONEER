using Pioneer.Ball;
using UnityEngine;

// A solid tile snaps the simulation to the adjacent cell on rebound. Keep the ball's
// drawn surface against the moving pad for that frame and rejoin the native trajectory.
[DefaultExecutionOrder(240)]
public sealed class ShooterImpactPose27 : MonoBehaviour
{
    Transform skin;
    BallController ball;
    Vector3 rest;
    Vector2 centre, normal;
    float tangent, origin, correction;
    bool pending;

    public static void Align(BallController ball, Vector2 centre, Vector2 normal, float tangent)
    {
        if (!ball.TryGetComponent<ShooterImpactPose27>(out var pose)) pose=ball.gameObject.AddComponent<ShooterImpactPose27>();
        if (!pose.skin)
        {
            pose.skin=ball.transform.Find("Plain Ball Surface");
            if (!pose.skin){pose.enabled=false;return;}
            pose.rest=pose.skin.localPosition;pose.ball=ball;
        }
        pose.centre=centre;pose.normal=normal;pose.tangent=tangent;pose.pending=true;pose.enabled=true;
    }
    void LateUpdate()
    {
        if(!skin || !ball || !ball.IsRunning || ball.IsDying){enabled=false;return;}
        float distance=Vector2.Dot((Vector2)ball.transform.position-centre,normal);
        if(pending)
        {
            pending=false;origin=distance;correction=distance-tangent;
        }
        float progress=Mathf.Clamp01((distance-origin)/.35f);
        if(progress>=1f || Vector2.Dot(ball.InteractionDirection,normal)<.95f){enabled=false;return;}
        skin.localPosition=rest+skin.parent.InverseTransformVector(-normal*correction*(1f-Mathf.SmoothStep(0f,1f,progress)));
    }
    void OnDisable(){if(skin)skin.localPosition=rest;}
}
