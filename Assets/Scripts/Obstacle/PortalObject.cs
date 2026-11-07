using UnityEngine;

namespace Pioneer.Objects
{
    public sealed class PortalObject : TransportObject
    {
        [SerializeField] private int portalIndex;
        protected override int ConnectionIndex => portalIndex;
    }
}
