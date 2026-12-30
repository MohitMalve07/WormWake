namespace WormWake
{
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        Results
    }

    public enum RegionId
    {
        GoldsandSea,
        SaltMirror,
        SunkenCity,
        BlackGlass
    }

    public enum WakeZone
    {
        Safe,
        Rumble,
        Teeth
    }

    public enum FlowStage
    {
        Still,
        Breeze,
        Gale,
        Storm
    }

    public enum LandingOutcome
    {
        Clean,
        Plain,
        FacePlant
    }

    public enum TrickType
    {
        AirMail,
        DentalWork,
        Threader,
        Express,
        LastStop,
        ToothFairy
    }

    public enum EnemyType
    {
        Scuttle,
        Prickler,
        Snatcher,
        Tumbler,
        Finback,
        Potshot,
        Sinker
    }

    public enum BossType
    {
        TollCrab,
        KiteBaron,
        Mabel
    }

    public enum KiteType
    {
        Tailwind,
        HeavyHeart,
        SnakeCharmer,
        DewCatcher,
        SilkScarf,
        HotSand,
        FoxFire,
        CactusBoots,
        SweetTooth,
        EmptyCanteen
    }

    public enum KiteComboType
    {
        None,
        WormTaxi,
        Meteor,
        CometPip
    }

    public enum BoardType
    {
        MabelsScale,
        TeaTray,
        ChurchDoor,
        TuningFork,
        Crocodile
    }

    public enum UpgradeType
    {
        DewMagnet,
        PipsSlingshot,
        Canteens,
        SlamPower,
        SoftKnees,
        GustLift,
        StickyBoots
    }

    public enum EncounterType
    {
        Oasis,
        KiteOasis,
        RegionTransition,
        Boss
    }

    public enum AudioBus
    {
        Master,
        Music,
        Ambience,
        Sfx,
        Ui
    }

    public enum RewardedAdPlacement
    {
        DoubleDew,
        Tickle,
        DigAgain,
        Peddler,
        ExtraRoute
    }

    public enum PurchaseResult
    {
        Success,
        InsufficientDew,
        Locked,
        MaxLevel,
        AlreadyOwned,
        Invalid
    }
}
