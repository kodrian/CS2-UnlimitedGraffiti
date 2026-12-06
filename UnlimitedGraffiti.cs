using System.Runtime.InteropServices;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes;
using CounterStrikeSharp.API.Core.Capabilities;
using Microsoft.Extensions.Logging;
using MenuManager;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using CounterStrikeSharp.API.Modules.Menu;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;

namespace UnlimitedGraffiti;

public sealed class GraffitiOption
{
    public string Name { get; set; } = "Graffiti";
    public int Id { get; set; }
    public int TintId { get; set; }
}

public sealed class GraffitiConfig : BasePluginConfig
{
    public bool Enabled { get; set; } = true;
    public int GraffitiId { get; set; } = 1653;
    public int TintId { get; set; } = 0;
    public float CooldownSeconds { get; set; } = 3;
    public int MaxActiveSprays { get; set; } = 128;
    public int GraffitiLifetimeRounds { get; set; } = 5;
    public List<GraffitiOption> Graffiti { get; set; } = LoadDefaults();

    internal static List<GraffitiOption> LoadDefaults()
    {
        using var stream = typeof(GraffitiConfig).Assembly
            .GetManifestResourceStream("UnlimitedGraffiti.graffiti.json")!;
        using var reader = new StreamReader(stream);
        return System.Text.Json.JsonSerializer.Deserialize<List<GraffitiOption>>(reader.ReadToEnd())!;
    }
}

[MinimumApiVersion(291)]
public sealed class UnlimitedGraffiti : BasePlugin, IPluginConfig<GraffitiConfig>
{
    public override string ModuleName => "Unlimited Graffiti";
    public override string ModuleVersion => "1.5.5";
    public override string ModuleAuthor => "KodrianGaming";
    public override string ModuleDescription => "Graffiti pa kufi me !spray ne serverin community.";
    public GraffitiConfig Config { get; set; } = new();

    private MemoryFunctionWithReturn<nint, nint, nint, nint, nint> _trace = null!;
    private readonly Dictionary<int, long> _lastSpray = new();
    private readonly Dictionary<ulong, SavedGraffiti?> _selected = new();
    private SelectionStore _selectionStore = null!;
    private readonly HashSet<int> _menus = new();
    private readonly PluginCapability<IMenuApi> _menuCapability = new("menu:nfcore");
    private IMenuApi? _menuApi;
    private sealed record ActiveSpray(CHandle<CPlayerSprayDecal> Handle, int ExpiresAtRound);
    private readonly Queue<ActiveSpray> _sprays = new();
    private int _roundNumber;
    private readonly List<CHandle<CSoundEventEntity>> _sounds = new();

    public void OnConfigParsed(GraffitiConfig config)
    {
        if (config.GraffitiId <= 0 || config.GraffitiId > ushort.MaxValue)
            throw new ArgumentException("GraffitiId duhet te jete nje ID graffiti e vlefshme.");
        if (config.TintId < 0 || config.TintId > 65535)
            throw new ArgumentException("TintId duhet te jete midis 0 dhe 65535.");
        if (!float.IsFinite(config.CooldownSeconds))
            throw new ArgumentException("CooldownSeconds duhet te jete numer i fundem.");
        if (config.Graffiti == null || config.Graffiti.Count == 0 || config.Graffiti.Any(option =>
                option == null || string.IsNullOrWhiteSpace(option.Name) || option.Id <= 0
                || option.Id > ushort.MaxValue || option.TintId < 0 || option.TintId > 65535))
            throw new ArgumentException("Graffiti duhet te kete modele me emer, ID dhe TintId te vlefshem.");
        config.CooldownSeconds = Math.Clamp(config.CooldownSeconds, 0.5f, 300);
        config.MaxActiveSprays = Math.Clamp(config.MaxActiveSprays, 1, 256);
        config.GraffitiLifetimeRounds = Math.Clamp(config.GraffitiLifetimeRounds, 1, 20);
        // Upgrade the original three-item catalog even if the old config is retained.
        if (config.Graffiti.Count == 3
            && config.Graffiti.Select(x => x.Id).Order().SequenceEqual(new[] { 1653, 1654, 1655 })
            && config.Graffiti.All(x => x.TintId == 0))
            config.Graffiti = GraffitiConfig.LoadDefaults();
        var defaults = GraffitiConfig.LoadDefaults();
        // Upgrade bundled catalogs retained from older installations.
        int[] retiredIds = { 1806, 1807, 1808, 1809, 1810, 1811, 1812, 1813, 1814,
            1815, 1816, 1817, 1818, 1819, 6709, 6710, 6711, 6717, 6725, 6728 };
        var bundledIds = defaults.Select(x => x.Id).Concat(retiredIds).ToHashSet();
        if (config.Graffiti.Count is 50 or 62 or 70
            && config.Graffiti.All(x => x.TintId == 0 && bundledIds.Contains(x.Id)))
            config.Graffiti = defaults;
        Config = config;
        _selected.Clear();
        CloseMenus();
    }

    public override void Load(bool hotReload)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("Ky version eshte pergatitur per Linux.");

        _trace = new(GameData.GetSignature("UnlimitedGraffiti_IsAbleToApplySpray"));
        _selectionStore = new SelectionStore(Path.Combine(ModuleDirectory, "data", "players"));
        AddCommand("css_spray", "Vendos graffiti ne mur pa shpenzuar charges.", Spray);
        AddCommand("css_graffiti", "Hap menune per zgjedhjen e graffiti-t.", OpenGraffitiMenu);

        RegisterListener<Listeners.OnClientDisconnect>(slot =>
        {
            CloseMenu(slot);
            _lastSpray.Remove(slot);
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            _lastSpray.Clear();
            _sprays.Clear();
            _roundNumber = 0;
            _sounds.Clear();
            CloseMenus();
        });
        RegisterEventHandler<EventRoundStart>((_, _) =>
        {
            _roundNumber++;
            RemoveExpiredSprays();
            _lastSpray.Clear();
            CloseMenus();
            return HookResult.Continue;
        });
    }

    public override void Unload(bool hotReload)
    {
        CloseMenus();
        ClearSprays();
        foreach (var sound in _sounds)
            if (sound.Value is { IsValid: true } entity)
                entity.Remove();
        _sounds.Clear();
    }

    private void OpenGraffitiMenu(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || player.IsBot)
            return;
        if (!Config.Enabled)
        {
            command.ReplyToCommand("[Graffiti] Plugin-i eshte i caktivizuar.");
            return;
        }
        try
        {
            _menuApi = _menuCapability.Get();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "MenuManagerCS2 API is unavailable.");
            _menuApi = null;
        }
        if (_menuApi == null)
        {
            command.ReplyToCommand("[Graffiti] Mungon MenuManagerCS2. Kontakto administratorin.");
            return;
        }
        // The exact provider and ButtonMenu type used by SimpleAdmin's dynamic menu.
        var menu = _menuApi.GetMenuForcetype("Graffiti by K0di", MenuType.ButtonMenu);
        menu.PostSelectAction = PostSelectAction.Close;
        int position = 0;
        foreach (var option in Config.Graffiti)
        {
            menu.AddMenuOption($"[{++position}/{Config.Graffiti.Count}] {option.Name}", (caller, _) =>
            {
                if (!caller.IsValid || !Config.Enabled)
                    return;
                if (caller.IsBot || caller.SteamID == 0)
                    return;
                var selection = new SavedGraffiti(option.Id, option.TintId);
                try
                {
                    _selectionStore.Save(caller.SteamID, selection);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Logger.LogError(exception, "Could not save graffiti for SteamID {SteamID}", caller.SteamID);
                    caller.PrintToChat("[Graffiti] Zgjedhja nuk u ruajt. Kontakto administratorin.");
                    return;
                }
                _selected[caller.SteamID] = selection;
                _menus.Remove(caller.Slot);
                caller.PrintToChat($"[Graffiti] U ruajt: {option.Name}. Shiko murin dhe shtyp T.");
                caller.PrintToChat("[Graffiti] Vetem nje here ne console: bind \"t\" \"css_spray\"");
            });
        }
        menu.Open(player);
        _menus.Add(player.Slot);
    }

    private void CloseMenu(int slot)
    {
        if (!_menus.Remove(slot))
            return;
        var player = Utilities.GetPlayerFromSlot(slot);
        if (player is { IsValid: true })
            _menuApi?.CloseMenu(player);
    }

    private SavedGraffiti? GetSelection(ulong steamId)
    {
        if (steamId == 0)
            return null;
        if (!_selected.TryGetValue(steamId, out var selected))
        {
            try { selected = _selectionStore.Read(steamId); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                Logger.LogError(exception, "Could not read graffiti for SteamID {SteamID}", steamId);
            }
            _selected[steamId] = selected;
        }
        // If an admin removes a model, use the default without deleting the saved choice.
        return selected != null && Config.Graffiti.Any(x => x.Id == selected.Id && x.TintId == selected.TintId)
            ? selected : null;
    }

    private void CloseMenus()
    {
        foreach (int slot in _menus.ToArray())
            CloseMenu(slot);
    }
    private unsafe void Spray(CCSPlayerController? player, CommandInfo command)
    {
        if (!Config.Enabled)
        {
            command.ReplyToCommand("[Graffiti] Plugin-i eshte i caktivizuar.");
            return;
        }
        if (player == null || !player.IsValid || player.IsBot)
            return;
        var pawn = player.PlayerPawn.Value;
        if (!player.PawnIsAlive || pawn == null || !pawn.IsValid || player.TeamNum < 2)
        {
            command.ReplyToCommand("[Graffiti] Duhet te jesh gjalle per te bere spray.");
            return;
        }
        long now = Environment.TickCount64;
        if (_lastSpray.TryGetValue(player.Slot, out long previous))
        {
            double remaining = Config.CooldownSeconds - (now - previous) / 1000.0;
            if (remaining > 0)
            {
                command.ReplyToCommand($"[Graffiti] Prit edhe {remaining:0.0} sekonda.");
                return;
            }
        }
        var movement = pawn.MovementServices?.As<CCSPlayer_MovementServices>();
        if (movement == null)
            return;

        // Trace layout and decal construction adapted from Ian Lucas's
        // cs2-css-inventory-simulator (MIT); see THIRD-PARTY-LICENSE.txt.
        SprayTrace trace = default;
        if (_trace.Invoke(pawn.Handle, (nint)(&trace), 0, 0) != nint.Zero
            || !IsFinite(trace.EndPos) || !IsFinite(trace.HitNormal)
            || trace.HitNormal.LengthSquared() < 0.5f)
        {
            command.ReplyToCommand("[Graffiti] Afrohu te nje mur dhe shiko drejt tij.");
            return;
        }

        RemoveExpiredSprays();
        if (_sprays.Count >= Config.MaxActiveSprays)
        {
            command.ReplyToCommand("[Graffiti] Limiti i graffiti-ve aktive u arrit. Provo ne rundin tjeter.");
            return;
        }

        var decal = Utilities.CreateEntityByName<CPlayerSprayDecal>("player_spray_decal");
        if (decal == null || !decal.IsValid)
        {
            command.ReplyToCommand("[Graffiti] Nuk u krijua graffiti. Provo perseri.");
            return;
        }
        var end = new Vector(trace.EndPos.X, trace.EndPos.Y, trace.EndPos.Z);
        decal.EndPos.Add(end);
        decal.Start.Add(end);
        decal.Left.Add(movement.Left);
        decal.Normal.Add(new Vector(trace.HitNormal.X, trace.HitNormal.Y, trace.HitNormal.Z));
        decal.AccountID = (uint)player.SteamID;
        var selected = GetSelection(player.SteamID);
        decal.Player = selected?.Id ?? Config.GraffitiId;
        decal.TintID = selected?.TintId ?? Config.TintId;
        decal.DispatchSpawn();
        _sprays.Enqueue(new ActiveSpray(new CHandle<CPlayerSprayDecal>(decal.EntityHandle.Raw),
            _roundNumber + Config.GraffitiLifetimeRounds));
        _lastSpray[player.Slot] = now;
        PlaySpraySound(pawn, end);
        // No inventory consumption: this creates only a server-side decal.
    }

    private void PlaySpraySound(CCSPlayerPawn pawn, Vector position)
    {
        // A world sound includes the spraying player and other nearby listeners.
        var sound = Utilities.CreateEntityByName<CSoundEventEntity>("snd_event_point");
        if (sound is not { IsValid: true })
        {
            Logger.LogWarning("Could not create the graffiti sound emitter.");
            return;
        }
        sound.SoundName = "SprayCan.Paint";
        sound.StartOnSpawn = false;
        sound.ToLocalPlayer = false;
        sound.Source.Raw = pawn.EntityHandle.Raw;
        sound.Teleport(position, null, null);
        sound.DispatchSpawn();
        sound.AcceptInput("StartSound", pawn, pawn);
        var handle = new CHandle<CSoundEventEntity>(sound.EntityHandle.Raw);
        _sounds.Add(handle);
        AddTimer(5.0f, () =>
        {
            if (handle.Value is { IsValid: true } entity)
                entity.Remove();
            _sounds.Remove(handle);
        }, TimerFlags.STOP_ON_MAPCHANGE);
    }

    private static bool IsFinite(System.Numerics.Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static void RemoveSpray(CHandle<CPlayerSprayDecal> handle)
    {
        if (handle.Value is { IsValid: true } decal)
            decal.Remove();
    }

    private void ClearSprays()
    {
        while (_sprays.TryDequeue(out var spray))
            RemoveSpray(spray.Handle);
    }

    private void RemoveExpiredSprays()
    {
        int count = _sprays.Count;
        for (int i = 0; i < count; i++)
        {
            var spray = _sprays.Dequeue();
            if (!spray.Handle.IsValid)
                continue;
            if (_roundNumber >= spray.ExpiresAtRound)
                RemoveSpray(spray.Handle);
            else
                _sprays.Enqueue(spray);
        }
    }
}

// Native CS2 layout from cs2-css-inventory-simulator; may change with game updates.
[StructLayout(LayoutKind.Explicit, Size = 0xC0)]
internal struct SprayTrace
{
    [FieldOffset(0x84)] public System.Numerics.Vector3 EndPos;
    [FieldOffset(0x90)] public System.Numerics.Vector3 HitNormal;
}


