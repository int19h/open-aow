using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Aow.Game.Layout;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// The game's interface: the interface graphics, the fonts and the dialog modules of the screens,
// one instance of each module type, in place of the Delphi form globals. The UI host creates the
// context after the game root is known, GameLayouts loads the modules into it in the startup
// order, and the host disposes it on shutdown. A module reads the others through the context it
// was created with (UIModule.UI).
//
// The context fills while the modules load: a module is published before its layout runs, as
// Application.CreateForm published the global, so the layout of a later module reads the earlier
// ones through the context. A context that loaded only some modules, as a test builds one, reads
// null for a module it does not hold. The module properties read as non-null, because the game
// loads every module before a window opens, and code that tests for a module asks Find.
//
// The context carries the game engine the host owns, so the modules reach it as UI.Engine.
public sealed class UIContext(GameEngine engine)
{
    // One slot per module type, at the type's immutable ModuleSlot index. A Type key takes no
    // identity hash, which game code keeps out (issue 417).
    private readonly List<DataModule?> _modules = [];

    public GameEngine Engine { get; } = engine;

    /// <summary>Every form of the game, for a tool that looks at all of them.</summary>
    internal IEnumerable<DataModule> Modules => _modules.OfType<DataModule>();

    public UIGraphics Graphics => Module<UIGraphics>();
    public UIFonts Fonts => Module<UIFonts>();
    public General General => Module<General>();
    public TargetSelectionDialog TargetSelectionDialog => Module<TargetSelectionDialog>();
    public SetupEvents SetupEvents => Module<SetupEvents>();
    public MapEvents MapEvents => Module<MapEvents>();
    public CombatMapEvents CombatMapEvents => Module<CombatMapEvents>();
    public TitleWindow TitleWindow => Module<TitleWindow>();
    public PopupWindows PopupWindows => Module<PopupWindows>();
    public TaskBar TaskBar => Module<TaskBar>();
    public ScannerWindow ScannerWindow => Module<ScannerWindow>();
    public MapWindow MapWindow => Module<MapWindow>();
    public InfoWindow InfoWindow => Module<InfoWindow>();
    public ConfirmationDialog ConfirmationDialog => Module<ConfirmationDialog>();
    public ControlWindow ControlWindow => Module<ControlWindow>();
    public UnitBanner UnitBanner => Module<UnitBanner>();
    public UnitWindow UnitWindow => Module<UnitWindow>();
    public ChatWindow ChatWindow => Module<ChatWindow>();
    public MultiWindow MultiWindow => Module<MultiWindow>();
    public FileDialogWindow FileDialogWindow => Module<FileDialogWindow>();
    public PlayerInfoWindow PlayerInfoWindow => Module<PlayerInfoWindow>();
    public ProgressDialog ProgressDialog => Module<ProgressDialog>();
    public SoundDialog SoundDialog => Module<SoundDialog>();
    public VideoDialog VideoDialog => Module<VideoDialog>();
    public FastBattleWindow FastBattleWindow => Module<FastBattleWindow>();
    public PyreScreen PyreScreen => Module<PyreScreen>();
    public NewTurnDialog NewTurnDialog => Module<NewTurnDialog>();
    public ArmyEventDialog ArmyEventDialog => Module<ArmyEventDialog>();
    public CityJoinDialog CityJoinDialog => Module<CityJoinDialog>();
    public ItemBanner ItemBanner => Module<ItemBanner>();
    public CityRebelDialog CityRebelDialog => Module<CityRebelDialog>();
    public FactionSelectionWindow FactionSelectionWindow => Module<FactionSelectionWindow>();
    public MessageReceiveDialog MessageReceiveDialog => Module<MessageReceiveDialog>();
    public HeroInfoDialog HeroInfoDialog => Module<HeroInfoDialog>();
    public PartyJoinDialog PartyJoinDialog => Module<PartyJoinDialog>();
    public ArmyInfoDialog ArmyInfoDialog => Module<ArmyInfoDialog>();
    public WorldMap WorldMap => Module<WorldMap>();
    public CombatUnitInfo CombatUnitInfo => Module<CombatUnitInfo>();
    public CombatScanner CombatScanner => Module<CombatScanner>();
    public ScenarioSetup ScenarioSetup => Module<ScenarioSetup>();
    public CombatChoice CombatChoice => Module<CombatChoice>();
    public RelationWindow RelationWindow => Module<RelationWindow>();
    public UnitSelectionDialog UnitSelectionDialog => Module<UnitSelectionDialog>();
    public ArenaDialog ArenaDialog => Module<ArenaDialog>();
    public ConstructDialog ConstructDialog => Module<ConstructDialog>();
    public MagicWindow MagicWindow => Module<MagicWindow>();
    public WizardsTowerDialog WizardsTowerDialog => Module<WizardsTowerDialog>();
    public PowerDialog PowerDialog => Module<PowerDialog>();
    public SpellBook SpellBook => Module<SpellBook>();
    public LeaderSetupWindow LeaderSetupWindow => Module<LeaderSetupWindow>();
    public CosmagicSurgeryDialog CosmagicSurgeryDialog => Module<CosmagicSurgeryDialog>();
    public HeroUpgradeDialog HeroUpgradeDialog => Module<HeroUpgradeDialog>();
    public EmailGameSettingsDialog EmailGameSettingsDialog => Module<EmailGameSettingsDialog>();
    public CastUnitSpellDialog CastUnitSpellDialog => Module<CastUnitSpellDialog>();
    public DisjunctionDialog DisjunctionDialog => Module<DisjunctionDialog>();
    public HeroJoinDialog HeroJoinDialog => Module<HeroJoinDialog>();
    public ResultsWindow ResultsWindow => Module<ResultsWindow>();
    public SynchronizeDialog SynchronizeDialog => Module<SynchronizeDialog>();
    public CityScreen CityScreen => Module<CityScreen>();
    public ProductionScreen ProductionScreen => Module<ProductionScreen>();
    public RealmWindow RealmWindow => Module<RealmWindow>();
    public CampaignTransferDialog CampaignTransferDialog => Module<CampaignTransferDialog>();
    public TitleScene TitleScene => Module<TitleScene>();
    public IntroScene IntroScene => Module<IntroScene>();
    public SendEmailGameDialog SendEmailGameDialog => Module<SendEmailGameDialog>();
    public EmailSettingsDialog EmailSettingsDialog => Module<EmailSettingsDialog>();
    public Pop3Dialog Pop3Dialog => Module<Pop3Dialog>();
    public SmtpDialog SmtpDialog => Module<SmtpDialog>();
    public HelpWindow HelpWindow => Module<HelpWindow>();
    public CampaignJoinDialog CampaignJoinDialog => Module<CampaignJoinDialog>();
    public ItemsFoundDialog ItemsFoundDialog => Module<ItemsFoundDialog>();
    public GamePlayDialog GamePlayDialog => Module<GamePlayDialog>();
    public PasswordDialog PasswordDialog => Module<PasswordDialog>();
    public InfoBanner InfoBanner => Module<InfoBanner>();
    public MessageDialog MessageDialog => Module<MessageDialog>();
    public TutorialWindow TutorialWindow => Module<TutorialWindow>();
    public CampaignSettingsDialog CampaignSettingsDialog => Module<CampaignSettingsDialog>();

    // The debug message window lives in the confirmation dialog's form.
    public DebugWindow DebugWindow => ConfirmationDialog.Debug;

    // Loads a module through the session: the module is published, its layout runs, and a layout
    // that raises removes the module again and destroys it (LayoutSession.Load).
    public T Load<T>(LayoutSession session, T module) where T : DataModule, ILayoutModule
    {
        session.Load(module, publish: published =>
        {
            Slot<T>() = published;
        });
        return module;
    }

    // Publishes a module that is already built, such as a module the startup publishes only after
    // its layout ran, or a test module without a layout.
    public T Add<T>(T module) where T : DataModule
    {
        Slot<T>() = module;
        return module;
    }

    // The module, or null when this context has not loaded it.
    public T? Find<T>() where T : DataModule => Module<T>();

    // Every module lets go of the world that closed, also after one that fails. The first failure leaves, and the
    // engine logs it.
    internal void ForgetWorld()
    {
        TeardownSequence teardown = new();
        foreach (UIModule module in _modules.OfType<UIModule>())
        {
            teardown.Step(module.GetType().Name, step: module.ForgetWorld);
        }

        teardown.Finish();
    }

    private T Module<T>() where T : DataModule
        => ModuleSlot<T>.Index >= 0 && ModuleSlot<T>.Index < _modules.Count ? (T)_modules[ModuleSlot<T>.Index]! : null!;

    private ref DataModule? Slot<T>() where T : DataModule
    {
        int index = ModuleSlot<T>.Index;
        if (index < 0)
        {
            throw new InvalidOperationException($"Unknown UI module type {typeof(T).FullName}.");
        }

        while (_modules.Count <= index)
        {
            _modules.Add(null);
        }

        return ref CollectionsMarshal.AsSpan(_modules)[index];
    }

    // The module types. The place of a type in the list is its slot, and a new module goes to the end.
    private static readonly ImmutableArray<Type> s_moduleTypes =
    [
        typeof(UIGraphics),
        typeof(UIFonts),
        typeof(General),
        typeof(TargetSelectionDialog),
        typeof(SetupEvents),
        typeof(MapEvents),
        typeof(CombatMapEvents),
        typeof(TitleWindow),
        typeof(PopupWindows),
        typeof(TaskBar),
        typeof(ScannerWindow),
        typeof(MapWindow),
        typeof(InfoWindow),
        typeof(ConfirmationDialog),
        typeof(ControlWindow),
        typeof(UnitBanner),
        typeof(UnitWindow),
        typeof(ChatWindow),
        typeof(MultiWindow),
        typeof(FileDialogWindow),
        typeof(PlayerInfoWindow),
        typeof(ProgressDialog),
        typeof(SoundDialog),
        typeof(VideoDialog),
        typeof(FastBattleWindow),
        typeof(PyreScreen),
        typeof(NewTurnDialog),
        typeof(ArmyEventDialog),
        typeof(CityJoinDialog),
        typeof(ItemBanner),
        typeof(CityRebelDialog),
        typeof(FactionSelectionWindow),
        typeof(MessageReceiveDialog),
        typeof(HeroInfoDialog),
        typeof(PartyJoinDialog),
        typeof(ArmyInfoDialog),
        typeof(WorldMap),
        typeof(CombatUnitInfo),
        typeof(CombatScanner),
        typeof(ScenarioSetup),
        typeof(CombatChoice),
        typeof(RelationWindow),
        typeof(UnitSelectionDialog),
        typeof(ArenaDialog),
        typeof(ConstructDialog),
        typeof(MagicWindow),
        typeof(WizardsTowerDialog),
        typeof(PowerDialog),
        typeof(SpellBook),
        typeof(LeaderSetupWindow),
        typeof(CosmagicSurgeryDialog),
        typeof(HeroUpgradeDialog),
        typeof(EmailGameSettingsDialog),
        typeof(CastUnitSpellDialog),
        typeof(DisjunctionDialog),
        typeof(HeroJoinDialog),
        typeof(ResultsWindow),
        typeof(SynchronizeDialog),
        typeof(CityScreen),
        typeof(ProductionScreen),
        typeof(RealmWindow),
        typeof(CampaignTransferDialog),
        typeof(TitleScene),
        typeof(IntroScene),
        typeof(SendEmailGameDialog),
        typeof(EmailSettingsDialog),
        typeof(Pop3Dialog),
        typeof(SmtpDialog),
        typeof(HelpWindow),
        typeof(CampaignJoinDialog),
        typeof(ItemsFoundDialog),
        typeof(GamePlayDialog),
        typeof(PasswordDialog),
        typeof(InfoBanner),
        typeof(MessageDialog),
        typeof(TutorialWindow),
        typeof(CampaignSettingsDialog),
    ];

    // The slot index is fixed for each module type. It has no process counter and hashes nothing.
    private static class ModuleSlot<T> where T : DataModule
    {
        public static int Index { get; } = s_moduleTypes.IndexOf(typeof(T));
    }
}
