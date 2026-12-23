// ValheimTrollInventory.cs - D-173 (Architecture V2, P6): ITrollInventory over the troll's ZDO chests ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     D-173 (Architecture V2, P6): ITrollInventory over the troll's ZDO chests (BackpackStore). Reads only; false /
///     true safe defaults without a valid network view.
/// </summary>
internal sealed class ValheimTrollInventory : ITrollInventory
{
    private readonly ZNetView _view;

    internal ValheimTrollInventory(ZNetView view)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollInventory.ValheimTrollInventory", RuleLog.StatusSeconds))
        {
            ModLog.Every("ValheimTrollInventory.ValheimTrollInventory", RuleLog.StatusSeconds,
                $"ValheimTrollInventory.ValheimTrollInventory(view={view})");
        }

        _view = view;
    }

    public bool IsFull => _view != null && _view.IsValid() && BackpackStore.IsFullCached(_view.GetZDO());
    public bool HasSpace => _view != null && _view.IsValid() && !BackpackStore.IsFullCached(_view.GetZDO());
}
