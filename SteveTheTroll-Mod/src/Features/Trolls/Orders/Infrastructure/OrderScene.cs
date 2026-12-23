// OrderScene.cs - What the attack key sees in one frame: the key facts, the nearest own troll, whether ...

using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Infrastructure;

/// <summary>
///     What the attack key sees in one frame: the key facts, the nearest own troll, whether it can be steered from here
///     and what the crosshair is on. A plain struct, filled step by step by TrollOrders and TrollOrderScene (no object
///     per frame, rule 38).
/// </summary>
internal struct OrderScene
{
    internal Player Player;
    internal bool Pressed, Alive, Blocked, Steer;
    internal Character Troll, Creature;
    internal GameObject Source;
    internal ZNetView View;
}
