namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class BuiltInEngineProbe : IEngineInstallationProbe
{
    private const string DesktopLayout = "desktop";
    private const string MacOsAppLayout = "macos-app";
    private const string ExeGlob = "*.exe";
    private const string X64Glob = "*.x86_64";
    private const string X86Glob = "*.x86";
    private const string ShGlob = "*.sh";
    private const string MacOsEntries = "Contents/MacOS/*";
    private const string GameExe = "Game.exe";
    private const string NwEntry = "nw";
    private const string IndexHtml = "index.html";
    private const string SystemJson = "data/System.json";
    private const string GameTitlePointer = "/gameTitle";
    private const string NotificationHelper = "notification_helper.exe";
    private const string UnrealEngineDir = "Engine/";
    private const int UnityAppInfoTitleLine = 2;

    private static readonly byte[] GodotPckMagic = [0x47, 0x44, 0x50, 0x43];
    private static readonly byte[] KiriKiriXp3Magic =
    [
        0x58,
        0x50,
        0x33,
        0x0D,
        0x0A,
        0x20,
        0x0A,
        0x1A,
        0x8B,
        0x67,
        0x01,
    ];
    private static readonly byte[] UnityFsMagic = [0x55, 0x6E, 0x69, 0x74, 0x79, 0x46, 0x53, 0x00];

    private static readonly string[] NwJsGenericStems = [NwEntry, "nwjs"];
    private static readonly string[] RpgMakerIgnoreEntries = [NotificationHelper];
    private static readonly EntryPattern[] RpgMakerWebEntries =
    [
        new(GameExe),
        new(ExeGlob),
        new(NwEntry),
        new(IndexHtml),
    ];

    private static readonly EngineDefinition[] Engines =
    [
        new(
            "godot",
            "Godot",
            [
                new(
                    DesktopLayout,
                    [new(ExeGlob), new(X64Glob), new(X86Glob), new("*", RequireExtensionless: true)],
                    Companions: [FileProbe.Magic("{stem}.pck", GodotPckMagic)]
                ),
                new(
                    "web",
                    [new("*.html")],
                    Companions: [FileProbe.Path("{stem}.js"), FileProbe.Magic("{stem}.pck", GodotPckMagic)],
                    Titles: [new("{stem}.html", InstallationTitleReader.ReadHtmlTitle)]
                ),
                new(
                    MacOsAppLayout,
                    [new(MacOsEntries)],
                    Anchors: [FileProbe.Magic("Contents/Resources/*.pck", GodotPckMagic)]
                ),
            ]
        ),
        new(
            "kirikiri",
            "KiriKiri",
            [new(DesktopLayout, [new(ExeGlob)], Anchors: [FileProbe.Magic("data.xp3", KiriKiriXp3Magic)])]
        ),
        new(
            "renpy",
            "Ren\u2019Py",
            [
                new(
                    DesktopLayout,
                    [new(ExeGlob), new(ShGlob), new("*.py")],
                    Anchors:
                    [
                        FileProbe.Path("renpy/"),
                        FileProbe.Any(
                            FileProbe.Path("renpy/bootstrap.py"),
                            FileProbe.Path("renpy/__init__.py"),
                            FileProbe.Path("renpy/common/")
                        ),
                        FileProbe.Any(
                            FileProbe.Path("game/*.rpa"),
                            FileProbe.Path("game/*.rpy"),
                            FileProbe.Path("game/*.rpyc")
                        ),
                    ]
                ),
                new(
                    MacOsAppLayout,
                    [new(MacOsEntries)],
                    Anchors:
                    [
                        FileProbe.Path("Contents/Resources/autorun/renpy/"),
                        FileProbe.Path("Contents/Resources/autorun/game/"),
                    ]
                ),
            ]
        ),
        new(
            "rgss",
            "RPG Maker RGSS",
            [
                new(
                    DesktopLayout,
                    [new(GameExe), new(ExeGlob)],
                    Anchors:
                    [
                        FileProbe.Path("Game.ini"),
                        FileProbe.Any(
                            FileProbe.Path("*.rgssad"),
                            FileProbe.Path("*.rgss2a"),
                            FileProbe.Path("*.rgss3a"),
                            FileProbe.Path("Data/Scripts.rxdata"),
                            FileProbe.Path("Data/Scripts.rvdata2"),
                            FileProbe.Path("Data/Scripts.rvdata")
                        ),
                    ],
                    Titles: [new("Game.ini", file => InstallationTitleReader.ReadIni(file, "Game", "Title"))]
                ),
            ],
            GenericStems: ["rpg_rt", "player"]
        ),
        new(
            "rmmv",
            "RPG Maker MV",
            [
                new(
                    "nwjs",
                    [new(GameExe), new(ExeGlob), new(NwEntry), new("www/index.html")],
                    Anchors: [FileProbe.Path("www/js/rpg_core.js"), FileProbe.Path("www/data/System.json")],
                    Titles:
                    [
                        new("www/data/System.json", file =>
                            InstallationTitleReader.ReadJsonPointer(file, GameTitlePointer)
                        ),
                        new("www/package.json", file => InstallationTitleReader.ReadJsonPointer(file, "/window/title")),
                    ]
                ),
                new(
                    "web",
                    RpgMakerWebEntries,
                    Anchors: [FileProbe.Path("js/rpg_core.js"), FileProbe.Path(SystemJson)],
                    Titles: [new(SystemJson, file => InstallationTitleReader.ReadJsonPointer(file, GameTitlePointer))]
                ),
            ],
            IgnoreEntries: RpgMakerIgnoreEntries,
            GenericStems: NwJsGenericStems
        ),
        new(
            "rmmz",
            "RPG Maker MZ",
            [
                new(
                    "default",
                    RpgMakerWebEntries,
                    Anchors: [FileProbe.Path("js/rmmz_core.js"), FileProbe.Path(SystemJson)],
                    Titles: [new(SystemJson, file => InstallationTitleReader.ReadJsonPointer(file, GameTitlePointer))]
                ),
            ],
            IgnoreEntries: RpgMakerIgnoreEntries,
            GenericStems: NwJsGenericStems
        ),
        new(
            "unity",
            "Unity",
            [
                new(
                    DesktopLayout,
                    [new(X64Glob), new(X86Glob), new(ExeGlob), new("*", RequireExtensionless: true)],
                    Companions:
                    [
                        FileProbe.Any(
                            FileProbe.Path("{stem}_Data/globalgamemanagers"),
                            FileProbe.Magic("{stem}_Data/data.unity3d", UnityFsMagic)
                        ),
                    ],
                    Titles:
                    [
                        new("{stem}_Data/app.info", file =>
                            InstallationTitleReader.ReadLine(file, UnityAppInfoTitleLine)
                        ),
                    ]
                ),
                new(
                    MacOsAppLayout,
                    [new(MacOsEntries)],
                    Anchors: [FileProbe.Path("Contents/Resources/Data/globalgamemanagers")],
                    Titles:
                    [
                        new("Contents/Resources/Data/app.info", file =>
                            InstallationTitleReader.ReadLine(file, UnityAppInfoTitleLine)
                        ),
                    ]
                ),
            ],
            IgnoreEntries: ["UnityCrashHandler*"]
        ),
        new(
            "unreal",
            "Unreal",
            [
                new(
                    "shipping",
                    [new("{project}/Binaries/Win64/*-Shipping.exe"), new("{project}/Binaries/Linux/*-Shipping")],
                    Anchors: [FileProbe.Path(UnrealEngineDir)],
                    Companions: [FileProbe.Path("{project}/Content/Paks/*.pak")]
                ),
                new(
                    "bootstrap",
                    [new(ExeGlob), new(ShGlob)],
                    Anchors: [FileProbe.Path(UnrealEngineDir)],
                    Companions: [FileProbe.Path("{stem}/Content/Paks/*.pak")]
                ),
            ],
            IgnoreEntries: ["UE*PrereqSetup*.exe", "CrashReportClient*"],
            StripStemSuffixes: ["-Win64-Shipping", "-Linux-Shipping", "-Shipping"]
        ),
    ];

    public PlatformGame? Identify(InstallationDirectory directory) =>
        Engines
            .SelectMany(engine => engine.Layouts.Select(layout => layout.Match(directory, engine)))
            .FirstOrDefault(game => game is not null);
}
