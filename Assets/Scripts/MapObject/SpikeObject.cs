//// 역할: 사망 오브젝트로, 공이 닿으면 사망시킨다. 가시 블록만 사용함
//// 의존: GridObject(상속), BallModel
//// 가시에 쓴다. 그대로 써도 됨.
//using Pioneer.Ball;
//using Pioneer.Objects;
//using Pioneer.Sound;

//namespace Pioneer.Objects
//{
//    // 시범용 사망 블록·가시
//    public class SpikeObject : GridObject
//    {   
//        private ObjectSound objectSound;

//        public void Awake()
//        {
//            objectSound = GetComponent<ObjectSound>();
//        }
//        // 공을 사망시킨다 (연출 후 InGameManager가 정지 처리)
//        public override void ApplyState(BallModel model)
//        {   
//            objectSound?.PlayInteractionSound();
//            model.Kill();
//        }
//    }
//}