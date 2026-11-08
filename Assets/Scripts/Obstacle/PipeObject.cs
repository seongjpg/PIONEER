using UnityEngine;

namespace Pioneer.Objects
{
    public sealed class PipeObject : TransportObject
    {
        [SerializeField] private int pipeIndex;
        [SerializeField] private Vector2Int openingDirection = Vector2Int.right;

        protected override int ConnectionIndex => pipeIndex;
        public override bool IsSolid => true;
        protected override bool AllowsEntry(Vector2Int incoming) => incoming == -openingDirection;
        protected override Vector2Int ExitDirection(Vector2Int incoming) => openingDirection;
    }
}
