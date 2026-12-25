using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BazaarAccess.Accessibility;
using BazaarAccess.Core;
using BazaarGameShared;
using BazaarGameShared.Domain.Core.Types;
using HarmonyLib;
using TheBazaar;
using TheBazaar.AppFramework;
using TheBazaar.Assets.Scripts.ScriptableObjectsScripts;
using TheBazaar.UI;
using UnityEngine;

namespace BazaarAccess.Screens;

/// <summary>
/// Accessible screen for the collections menu.
/// Allows navigation through collection categories and items.
/// </summary>
public class CollectionScreen : BaseScreen
{
    public override string ScreenName => Loc.T("screen.collection.name");

    private Transform _root;
    private CollectionManager _collectionManager;
    private CollectionUIController _uiController;

    // Collection types (excluding Invalid, Chests, Count). Stash and Bank cosmetics came with the 2026 builds.
    private readonly BazaarInventoryTypes.ECollectionType[] _collectionTypes = new[]
    {
        BazaarInventoryTypes.ECollectionType.HeroSkins,
        BazaarInventoryTypes.ECollectionType.Boards,
        BazaarInventoryTypes.ECollectionType.CardSkins,
        BazaarInventoryTypes.ECollectionType.Carpets,
        BazaarInventoryTypes.ECollectionType.CardBacks,
        BazaarInventoryTypes.ECollectionType.Stash,
        BazaarInventoryTypes.ECollectionType.Bank,
        BazaarInventoryTypes.ECollectionType.Toys,
        BazaarInventoryTypes.ECollectionType.Album
    };

    private int _currentCategoryIndex = 0;
    private int _currentItemIndex = 0;
    private BazaarSaleItem[] _currentItems = Array.Empty<BazaarSaleItem>();
    private bool _inItemNavigation = false;

    public CollectionScreen(Transform root, CollectionUIController uiController) : base(root)
    {
        _root = root;
        _uiController = uiController;
        TryGetCollectionManager();
        LoadCurrentCategory();
        Plugin.Logger.LogInfo($"CollectionScreen created. CollectionManager: {(_collectionManager != null ? "found" : "NULL")}, UIController: {(_uiController != null ? "found" : "NULL")}");
    }

    protected override void BuildMenu()
    {
        // Menu is not used - we have custom navigation
    }

    private void TryGetCollectionManager()
    {
        if (_collectionManager == null)
        {
            _collectionManager = Services.Get<CollectionManager>();
        }
    }

    private void LoadCurrentCategory()
    {
        TryGetCollectionManager();

        var collectionType = _collectionTypes[_currentCategoryIndex];

        if (_collectionManager != null)
        {
            try
            {
                _currentItems = _collectionManager.GetPlayerCollectables(collectionType);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"CollectionScreen: Error getting collectables: {e.Message}");
                _currentItems = Array.Empty<BazaarSaleItem>();
            }
        }
        else
        {
            Plugin.Logger.LogWarning("CollectionScreen: CollectionManager is null");
            _currentItems = Array.Empty<BazaarSaleItem>();
        }

        _currentItemIndex = 0;

        Plugin.Logger.LogInfo($"CollectionScreen: Loaded {_currentItems.Length} items for {collectionType}");
    }

    internal static string GetCategoryName(BazaarInventoryTypes.ECollectionType type)
    {
        return type switch
        {
            BazaarInventoryTypes.ECollectionType.Stash => Loc.T("screen.collection.category.stash"),
            BazaarInventoryTypes.ECollectionType.Bank => Loc.T("screen.collection.category.bank"),
            BazaarInventoryTypes.ECollectionType.Toys => Loc.T("screen.collection.category.toys"),
            BazaarInventoryTypes.ECollectionType.HeroSkins => Loc.T("screen.collection.category.heroskins"),
            BazaarInventoryTypes.ECollectionType.Boards => Loc.T("screen.collection.category.boards"),
            BazaarInventoryTypes.ECollectionType.CardSkins => Loc.T("screen.collection.category.cardskins"),
            BazaarInventoryTypes.ECollectionType.Carpets => Loc.T("screen.collection.category.carpets"),
            BazaarInventoryTypes.ECollectionType.CardBacks => Loc.T("screen.collection.category.cardbacks"),
            BazaarInventoryTypes.ECollectionType.Album => Loc.T("screen.collection.category.albums"),
            _ => type.ToString()
        };
    }

    private string GetCurrentCategoryName()
    {
        return GetCategoryName(_collectionTypes[_currentCategoryIndex]);
    }

    private string GetItemSummary(BazaarSaleItem item)
    {
        var parts = new List<string>();

        // Name
        if (!string.IsNullOrEmpty(item.Name))
            parts.Add(item.Name);
        else
            parts.Add(Loc.T("screen.collection.item_unknown"));

        // Rarity
        // The server sends the rarity in English ("Gold"): use the localized tier name when it matches.
        // Default items (e.g. the starting stash) have the placeholder rarity "Invalid": not read.
        if (item.Rarity.Name != null && item.Rarity.Name != "Invalid")
        {
            bool isTier = System.Enum.IsDefined(typeof(ETier), item.Rarity.Name);
            parts.Add(isTier ? Gameplay.ItemReader.GetTierName((ETier)System.Enum.Parse(typeof(ETier), item.Rarity.Name)) : item.Rarity.Name);
        }

        // Equipped status
        if (_collectionManager != null && IsEquipped(item))
            parts.Add(Loc.T("screen.collection.equipped"));

        return string.Join(", ", parts);
    }

    public override void OnFocus()
    {
        Plugin.Logger.LogInfo("CollectionScreen.OnFocus called");
        AnnounceCurrentState();
    }

    private void AnnounceCurrentState()
    {
        string categoryName = GetCurrentCategoryName();
        int itemCount = _currentItems.Length;

        string message = Loc.Plural("screen.collection.category_summary", itemCount, categoryName, itemCount);

        if (itemCount > 0 && _inItemNavigation)
        {
            message += $". {GetItemSummary(_currentItems[_currentItemIndex])}";
        }

        TolkWrapper.Speak(message);
    }

    private void AnnounceCategory()
    {
        string categoryName = GetCurrentCategoryName();
        int itemCount = _currentItems.Length;
        TolkWrapper.Speak(Loc.Plural("screen.collection.category_summary", itemCount, categoryName, itemCount));
    }

    private void AnnounceCurrentItem()
    {
        if (_currentItems.Length == 0)
        {
            TolkWrapper.Speak(Loc.T("screen.collection.no_items"));
            return;
        }

        var item = _currentItems[_currentItemIndex];
        string summary = GetItemSummary(item);
        TolkWrapper.Speak(summary);
    }

    public override void HandleInput(AccessibleKey key)
    {
        Plugin.Logger.LogInfo($"CollectionScreen.HandleInput: {key}");

        switch (key)
        {
            case AccessibleKey.Back:
                GoBack();
                return;

            case AccessibleKey.Left:
                NavigateCategory(-1);
                return;

            case AccessibleKey.Right:
                NavigateCategory(1);
                return;

            case AccessibleKey.Up:
                NavigateItem(-1);
                return;

            case AccessibleKey.Down:
                NavigateItem(1);
                return;

            case AccessibleKey.Confirm:
                ConfirmItem();
                return;
        }
    }

    private void NavigateCategory(int direction)
    {
        _currentCategoryIndex += direction;

        if (_currentCategoryIndex < 0)
            _currentCategoryIndex = _collectionTypes.Length - 1;
        else if (_currentCategoryIndex >= _collectionTypes.Length)
            _currentCategoryIndex = 0;

        LoadCurrentCategory();
        _inItemNavigation = false;

        AnnounceCategory();
    }

    private void NavigateItem(int direction)
    {
        if (_currentItems.Length == 0)
        {
            TolkWrapper.Speak(Loc.T("screen.collection.no_items_category"));
            return;
        }

        _inItemNavigation = true;
        _currentItemIndex += direction;

        if (_currentItemIndex < 0)
            _currentItemIndex = _currentItems.Length - 1;
        else if (_currentItemIndex >= _currentItems.Length)
            _currentItemIndex = 0;

        AnnounceCurrentItem();
    }

    private void ConfirmItem()
    {
        if (_currentItems.Length == 0)
        {
            TolkWrapper.Speak(Loc.T("screen.collection.no_item_select"));
            return;
        }

        if (!_inItemNavigation)
        {
            // Enter item navigation mode
            _inItemNavigation = true;
            AnnounceCurrentItem();
            return;
        }

        var item = _currentItems[_currentItemIndex];

        // Check if already equipped
        if (_collectionManager != null && IsEquipped(item))
        {
            TolkWrapper.Speak(Loc.T("screen.collection.already_equipped", item.Name));
            return;
        }

        // Equip the item
        if (_collectionManager != null)
        {
            EquipItemAsync(item);
        }
    }

    private async void EquipItemAsync(BazaarSaleItem item)
    {
        try
        {
            TolkWrapper.Speak(Loc.T("screen.collection.equipping", item.Name));

            // A skin belongs to a specific hero (SkinAssetDataSO.hero). Equip it to THAT
            // hero, not to Data.SelectedHero, which is all CollectionManager.EquipCollectible supports.
            if (TryGetSkinHero(item, out var skinHero) && skinHero != Data.SelectedHero)
            {
                Plugin.Logger.LogInfo($"CollectionScreen: Equipping {item.Name} to its hero {skinHero}");
                await EquipForHero(item, skinHero);
            }
            else
            {
                await _collectionManager.EquipCollectible(item);
            }

            // The game reports a refused change in the task's result, not as an exception.
            TolkWrapper.Speak(Loc.T(IsEquipped(item) ? "screen.collection.equipped_done" : "screen.collection.equip_failed", item.Name));
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Failed to equip item: {e.Message}");
            TolkWrapper.Speak(Loc.T("screen.collection.equip_failed"));
        }
    }

    private bool IsEquipped(BazaarSaleItem item)
        => TryGetSkinHero(item, out var hero)
            ? (bool)AccessTools.Method(typeof(CollectionManager), "IsLoadoutItemEquipped").Invoke(null, new object[] { item, hero })
            : _collectionManager.IsCollectibleEquipped(item);

    // Same call as CollectionManager.SaveLoadoutItem, with an explicit hero (the session and its types are internal).
    private static Task EquipForHero(BazaarSaleItem item, EHero hero)
    {
        var sessionType = AccessTools.TypeByName("TheBazaar.Auth.AccountSessionCoordinator");
        var session = AccessTools.Method(typeof(Services), "Get", Type.EmptyTypes, new[] { sessionType }).Invoke(null, null);
        var sdkHero = AccessTools.Method(typeof(HeroManager), "ToSdkHero").Invoke(null, new object[] { hero });
        var type = AccessTools.Method(typeof(CollectionManager), "LoadoutType").Invoke(null, new object[] { item.CollectionType });
        return (Task)AccessTools.Method(sessionType, "SaveLoadoutItem")
            .Invoke(session, new[] { sdkHero, type, Guid.ParseExact(item.CollectionItemID, "N"), CancellationToken.None });
    }

    // BazaarSaleItem.AssetData is internal; read it by reflection to get the skin's hero.
    private static readonly FieldInfo _assetDataField =
        typeof(BazaarSaleItem).GetField("AssetData", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool TryGetSkinHero(BazaarSaleItem item, out EHero hero)
    {
        hero = default;
        if (item.CollectionType != BazaarInventoryTypes.ECollectionType.HeroSkins)
            return false;
        try
        {
            if (_assetDataField?.GetValue(item) is SkinAssetDataSO skin)
            {
                hero = skin.hero;
                return true;
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"CollectionScreen: could not read skin hero: {e.Message}");
        }
        return false;
    }

    private void GoBack()
    {
        Plugin.Logger.LogInfo("CollectionScreen.GoBack called");

        if (_inItemNavigation)
        {
            // Exit item navigation, stay in category view
            _inItemNavigation = false;
            AnnounceCategory();
            return;
        }

        if (NavigationMenuHelper.TryGoHome())
            return;

        // Older builds: the collection's own back button
        if (ClickBackButtonViaReflection())
            return;

        // Try to find and click ButtonCustom (used in Collection UI)
        if (ClickButtonCustomByName("backButton"))
            return;

        // Fallback to standard buttons
        if (!ClickButtonByName("backButton"))
        {
            if (!ClickButtonByName("BackButton"))
            {
                ClickButtonByName("HomeButton");
            }
        }
    }

    /// <summary>
    /// Clicks the back button using reflection to access the private field.
    /// </summary>
    private bool ClickBackButtonViaReflection()
    {
        if (_uiController == null)
        {
            Plugin.Logger.LogInfo("ClickBackButtonViaReflection: UIController is null");
            return false;
        }

        try
        {
            // Get the private backButton field
            var field = typeof(CollectionUIController).GetField("backButton", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
            {
                Plugin.Logger.LogInfo("ClickBackButtonViaReflection: backButton field not found");
                return false;
            }

            var backButton = field.GetValue(_uiController) as ButtonCustom;
            if (backButton == null)
            {
                Plugin.Logger.LogInfo("ClickBackButtonViaReflection: backButton is null");
                return false;
            }

            Plugin.Logger.LogInfo("ClickBackButtonViaReflection: Clicking back button");
            backButton.OnMouseClickCustom();
            return true;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"ClickBackButtonViaReflection error: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Finds and clicks a ButtonCustom by name.
    /// </summary>
    private bool ClickButtonCustomByName(string name)
    {
        if (Root == null) return false;

        var buttonCustoms = Root.GetComponentsInChildren<ButtonCustom>(true);
        foreach (var bc in buttonCustoms)
        {
            if (bc.gameObject.name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                bc.gameObject.activeInHierarchy)
            {
                Plugin.Logger.LogInfo($"Click ButtonCustom: {name}");
                bc.OnMouseClickCustom();
                return true;
            }
        }

        Plugin.Logger.LogInfo($"ButtonCustom not found: {name}");
        return false;
    }
}
