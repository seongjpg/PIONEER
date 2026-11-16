using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public abstract class TransportObject : GridObject
    {
        private ObjectSound _objectSound;

        protected abstract int ConnectionIndex { get; }
        protected virtual bool AllowsEntry(Vector2Int incoming) => true;
        protected virtual Vector2Int ExitDirection(Vector2Int incoming) => incoming;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        internal void PlayTransportSound()
        {
            _objectSound?.PlayInteractionSound();
        }

        public bool TryGetExit(Vector2Int incoming, out TransportObject exit, out Vector2Int direction)
        {
            exit = null;
            direction = incoming;
            if (Map == null || !AllowsEntry(incoming)) return false;

            TransportObject partner = null;
            foreach (TransportObject candidate in Map.GetComponentsInChildren<TransportObject>())
            {
                if (candidate == this || candidate.Map != Map || !candidate.isActiveAndEnabled ||
                    candidate.GetType() != GetType() || candidate.ConnectionIndex != ConnectionIndex)
                    continue;

                if (partner != null) return false;
                partner = candidate;
            }

            if (partner == null) return false;

            direction = partner.ExitDirection(incoming);
            Vector3Int nextCell = partner.Cell + (Vector3Int)direction;
            if (!Map.MapGrid.IsInside(nextCell) || Map.GetObjectAt(nextCell)?.IsSolid == true)
                return false;

            exit = partner;
            return true;
        }
    }
}
