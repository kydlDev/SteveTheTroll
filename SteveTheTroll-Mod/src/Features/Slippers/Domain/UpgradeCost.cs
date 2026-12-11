using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Slippers.Domain;

/// <summary>
///     D-035 (user 2026-10-27): every upgrade of the slippers costs the SAME amount of each upgrade resource (2
///     TrollHide
///     + 2 Blueberries). Vanilla Piece.Requirement.GetAmount (1.0.20) multiplies m_amountPerLevel by (quality - 1) up
///     to quality 3 and by 4
///     + (quality - 4) / 2 from quality 4 on, so the slippers' 4th quality asked for 8. Pure logic (no game types):
///     unit-tested in SteveTheTroll-Mod/tests/Unit.
/// </summary>
internal static class UpgradeCost
{
    /// Amount of one requirement for crafting (quality 1) or upgrading to quality (2+): quality 1 = base amount, every
    /// upgrade = perLevel (+ the base amount when the requirement is an upgrader resource, as vanilla).
    public static int Amount(int quality, int baseAmount, int perLevel, bool upgraderResource)
    {
        if (RuleLog.Due("UpgradeCost.Amount", 2d))
        {
            RuleLog.Every("UpgradeCost.Amount", 2d,
                $"UpgradeCost.Amount(quality={quality}, baseAmount={baseAmount}, perLevel={perLevel}, " +
                $"upgraderResource={upgraderResource})");
        }

        if (quality <= 1)
        {
            {
                int amountResult = baseAmount;
                if (RuleLog.Due("UpgradeCost.Amount:23", 2d))
                {
                    RuleLog.Every("UpgradeCost.Amount:23", 2d, $"UpgradeCost.Amount: returns {amountResult} (line 23)");
                }

                return amountResult;
            }
        }

        int amount = perLevel + (upgraderResource ? baseAmount : 0);
        {
            int amountValue = amount < 0 ? 0 : amount;
            if (RuleLog.Due("UpgradeCost.Amount:27", 2d))
            {
                RuleLog.Every("UpgradeCost.Amount:27", 2d, $"UpgradeCost.Amount: returns {amountValue} (line 27)");
            }

            return amountValue;
        }
    }

    /// How many recipe requirements the constant-cost list must find: the requirement counts of the tracked items that
    /// are REGISTERED in ObjectDB right now. An item that is not registered (the main-menu ObjectDB, the mod or the
    /// feature switched off) has no recipe to find, so it expects nothing; 0 = nothing to check (user 2026-11-26: the
    /// old fixed sum gave a false CHECK OFF "requirements 0, expected 3"). Arrays of different length or null count
    /// only the pairs both have.
    public static int ExpectedRequirements(int[] requirementCounts, bool[] registered)
    {
        if (RuleLog.Due("UpgradeCost.ExpectedRequirements", 2d))
        {
            RuleLog.Every("UpgradeCost.ExpectedRequirements", 2d,
                $"UpgradeCost.ExpectedRequirements(requirementCounts={requirementCounts}, registered={registered})");
        }

        if (requirementCounts == null || registered == null)
        {
            {
                if (RuleLog.Due("UpgradeCost.ExpectedRequirements:39", 2d))
                {
                    RuleLog.Every("UpgradeCost.ExpectedRequirements:39", 2d,
                        $"UpgradeCost.ExpectedRequirements: returns 0 (line 39) - inputs " +
                        $"(requirementCounts={requirementCounts}, registered={registered})");
                }

                return 0;
            }
        }

        int sum = 0;
        for (int i = 0; i < requirementCounts.Length && i < registered.Length; i++)
        {
            if (registered[i] && requirementCounts[i] > 0)
            {
                sum += requirementCounts[i];
            }
        }

        {
            int expectedRequirements = sum;
            if (RuleLog.Due("UpgradeCost.ExpectedRequirements:51", 2d))
            {
                RuleLog.Every("UpgradeCost.ExpectedRequirements:51", 2d,
                    $"UpgradeCost.ExpectedRequirements: returns {expectedRequirements} (line 51)");
            }

            return expectedRequirements;
        }
    }
}
