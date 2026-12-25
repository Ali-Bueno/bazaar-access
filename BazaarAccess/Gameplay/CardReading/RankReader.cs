using System;
using BazaarGameShared.Domain.Core.Types;
using BazaarGameShared.TempoNet.Enums;
using HarmonyLib;
using TheBazaar;
using TheBazaar.AppFramework;

namespace BazaarAccess.Gameplay.CardReading;

/// <summary>
/// Reads player rank and game mode information.
/// </summary>
internal static class RankReader
{
    /// <summary>
    /// Gets the player's ranked rank (e.g., "Silver 3", "Gold 1", "Legendary").
    /// Reads AccountSessionCoordinator.RankStanding (internal), like the game's HeroBannerController.
    /// </summary>
    public static string GetPlayerRank()
    {
        try
        {
            var sessionType = AccessTools.TypeByName("TheBazaar.Auth.AccountSessionCoordinator");
            var session = AccessTools.Method(typeof(Services), "Get", Type.EmptyTypes, new[] { sessionType })?.Invoke(null, null);
            var standing = Traverse.Create(session).Property("RankStanding").GetValue();
            if (standing == null) return null;

            var sdkRank = Traverse.Create(standing).Property("Rank").GetValue();
            if (!(AccessTools.Method(typeof(HeroBannerController), "ToClientRank")?.Invoke(null, new[] { sdkRank }) is ERank rank)) return null;

            string rankName = TheBazaar.Utilities.LocalizableShared.GetLocalizedRank((int)rank);
            if (string.IsNullOrEmpty(rankName)) return null;

            if (rank == ERank.Legendary) return rankName;
            var progress = Traverse.Create(standing).Property("Progress").GetValue();
            int division = progress != null ? Traverse.Create(progress).Property("Division").GetValue<int>() : 0;
            return division > 0 ? $"{rankName} {division}" : rankName;
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogDebug($"GetPlayerRank error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Checks if the current game mode is ranked.
    /// </summary>
    public static bool IsRankedMode()
    {
        try
        {
            return ClientCache.RunConfig.HasData &&
                   ClientCache.RunConfig.Value.RunType == EPlayMode.Ranked;
        }
        catch
        {
            return false;
        }
    }
}
