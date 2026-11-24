// 역할: 공·반사 공에 붙여 트리거 접촉을 RunTraceRecorder에 알린다.
// 의존: RunTraceRecorder
// 비고: 에디터 전용. BallController와 같은 오브젝트에 붙으므로 공이 받는 트리거 접촉을 똑같이 받는다.
#if UNITY_EDITOR
using UnityEngine;

namespace Pioneer.Validation
{
    // 트리거 접촉 전달기
    public class ContactProbe : MonoBehaviour
    {
        public RunTraceRecorder Recorder;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (Recorder != null) Recorder.NotifyContact(other);
        }
    }
}
#endif