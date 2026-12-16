// Decal Master (c) Knife Entertainment, as Graphics shipped it (Shared/Standard Image Effects/Decal Master);
// ported unchanged apart from resource loading, in the assembly name the decal mods' prefabs expect.
using UnityEngine;

namespace Knife.DeferredDecals
{
    public class HeightmapsCollector : Texture2DArrayComposer
    {
        public HeightmapsCollector(int sizeX, int sizeY) : base(sizeX, sizeY, TextureFormat.RFloat, true)
        {
            alwaysGenerateOnUpdate = true;
        }
    }
}
