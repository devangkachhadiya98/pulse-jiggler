using Microsoft.UI;
using Windows.UI;

namespace PulseJiggler.App;

internal sealed record ThemePalette
{
    public required string Name
    {
        get; init;
    }
    public required bool IsDark
    {
        get; init;
    }
    public required Color Base
    {
        get; init;
    }
    public required Color Rail
    {
        get; init;
    }
    public required Color Card
    {
        get; init;
    }
    public required Color CardHover
    {
        get; init;
    }
    public required Color Elevated
    {
        get; init;
    }
    public required Color Inset
    {
        get; init;
    }
    public required Color Border
    {
        get; init;
    }
    public required Color BorderStrong
    {
        get; init;
    }
    public required Color TextMain
    {
        get; init;
    }
    public required Color TextMuted
    {
        get; init;
    }
    public required Color TextDim
    {
        get; init;
    }
    public required Color Accent
    {
        get; init;
    }
    public required Color Accent2
    {
        get; init;
    }
    public required Color Amber
    {
        get; init;
    }
    public required Color Rose
    {
        get; init;
    }

    public static readonly ThemePalette Obsidian = new()
    {
        Name = "Obsidian",
        IsDark = true,
        Base = ColorHelper.FromArgb(255, 0x08, 0x0D, 0x17),
        Rail = ColorHelper.FromArgb(255, 0x0C, 0x13, 0x22),
        Card = ColorHelper.FromArgb(255, 0x11, 0x1A, 0x2D),
        CardHover = ColorHelper.FromArgb(255, 0x16, 0x22, 0x3A),
        Elevated = ColorHelper.FromArgb(255, 0x1B, 0x29, 0x45),
        Inset = ColorHelper.FromArgb(255, 0x07, 0x0B, 0x14),
        Border = ColorHelper.FromArgb(36, 0x94, 0xA3, 0xB8),
        BorderStrong = ColorHelper.FromArgb(120, 0x38, 0xBD, 0xF8),
        TextMain = ColorHelper.FromArgb(255, 0xF1, 0xF5, 0xF9),
        TextMuted = ColorHelper.FromArgb(255, 0x94, 0xA3, 0xB8),
        TextDim = ColorHelper.FromArgb(255, 0x64, 0x74, 0x8B),
        Accent = ColorHelper.FromArgb(255, 0x38, 0xBD, 0xF8),
        Accent2 = ColorHelper.FromArgb(255, 0x10, 0xB9, 0x81),
        Amber = ColorHelper.FromArgb(255, 0xF5, 0x9E, 0x0B),
        Rose = ColorHelper.FromArgb(255, 0xF4, 0x3F, 0x5E)
    };

    public static readonly ThemePalette Aurora = new()
    {
        Name = "Aurora",
        IsDark = true,
        Base = ColorHelper.FromArgb(255, 0x06, 0x10, 0x13),
        Rail = ColorHelper.FromArgb(255, 0x09, 0x18, 0x1D),
        Card = ColorHelper.FromArgb(255, 0x0E, 0x22, 0x29),
        CardHover = ColorHelper.FromArgb(255, 0x13, 0x2D, 0x36),
        Elevated = ColorHelper.FromArgb(255, 0x18, 0x39, 0x44),
        Inset = ColorHelper.FromArgb(255, 0x05, 0x0E, 0x12),
        Border = ColorHelper.FromArgb(48, 0x2D, 0xD4, 0xBF),
        BorderStrong = ColorHelper.FromArgb(135, 0x2D, 0xD4, 0xBF),
        TextMain = ColorHelper.FromArgb(255, 0xF0, 0xFD, 0xFA),
        TextMuted = ColorHelper.FromArgb(255, 0x99, 0xF6, 0xE4),
        TextDim = ColorHelper.FromArgb(255, 0x5E, 0xEA, 0xD4),
        Accent = ColorHelper.FromArgb(255, 0x2D, 0xD4, 0xBF),
        Accent2 = ColorHelper.FromArgb(255, 0x81, 0x8C, 0xF8),
        Amber = ColorHelper.FromArgb(255, 0xF5, 0x9E, 0x0B),
        Rose = ColorHelper.FromArgb(255, 0xF4, 0x3F, 0x5E)
    };

    public static readonly ThemePalette OLED = new()
    {
        Name = "OLED",
        IsDark = true,
        Base = ColorHelper.FromArgb(255, 0x00, 0x00, 0x00),
        Rail = ColorHelper.FromArgb(255, 0x05, 0x05, 0x08),
        Card = ColorHelper.FromArgb(255, 0x0B, 0x0B, 0x12),
        CardHover = ColorHelper.FromArgb(255, 0x12, 0x12, 0x1E),
        Elevated = ColorHelper.FromArgb(255, 0x19, 0x19, 0x2B),
        Inset = ColorHelper.FromArgb(255, 0x04, 0x04, 0x09),
        Border = ColorHelper.FromArgb(56, 0xA8, 0x55, 0xF7),
        BorderStrong = ColorHelper.FromArgb(148, 0xA8, 0x55, 0xF7),
        TextMain = ColorHelper.FromArgb(255, 0xF8, 0xFA, 0xFC),
        TextMuted = ColorHelper.FromArgb(255, 0xA1, 0xA1, 0xAA),
        TextDim = ColorHelper.FromArgb(255, 0x71, 0x71, 0x7A),
        Accent = ColorHelper.FromArgb(255, 0xA8, 0x55, 0xF7),
        Accent2 = ColorHelper.FromArgb(255, 0x22, 0xD3, 0xEE),
        Amber = ColorHelper.FromArgb(255, 0xF5, 0x9E, 0x0B),
        Rose = ColorHelper.FromArgb(255, 0xF4, 0x3F, 0x5E)
    };

    public static readonly ThemePalette Daylight = new()
    {
        Name = "Daylight",
        IsDark = false,
        Base = ColorHelper.FromArgb(255, 0xEE, 0xF2, 0xF6),
        Rail = ColorHelper.FromArgb(255, 0xFF, 0xFF, 0xFF),
        Card = ColorHelper.FromArgb(255, 0xFF, 0xFF, 0xFF),
        CardHover = ColorHelper.FromArgb(255, 0xF8, 0xFA, 0xFC),
        Elevated = ColorHelper.FromArgb(255, 0xE2, 0xE8, 0xF0),
        Inset = ColorHelper.FromArgb(255, 0xF1, 0xF5, 0xF9),
        Border = ColorHelper.FromArgb(28, 0x0F, 0x17, 0x2A),
        BorderStrong = ColorHelper.FromArgb(115, 0x02, 0x84, 0xC7),
        TextMain = ColorHelper.FromArgb(255, 0x0F, 0x17, 0x2A),
        TextMuted = ColorHelper.FromArgb(255, 0x47, 0x55, 0x69),
        TextDim = ColorHelper.FromArgb(255, 0x64, 0x74, 0x8B),
        Accent = ColorHelper.FromArgb(255, 0x02, 0x84, 0xC7),
        Accent2 = ColorHelper.FromArgb(255, 0x05, 0x96, 0x69),
        Amber = ColorHelper.FromArgb(255, 0xD9, 0x77, 0x06),
        Rose = ColorHelper.FromArgb(255, 0xE1, 0x1D, 0x48)
    };

    public static ThemePalette Resolve(string? themeSetting, bool systemIsDark) => themeSetting switch
    {
        "Obsidian" or "Dark" => Obsidian,
        "Aurora" => Aurora,
        "OLED" => OLED,
        "Daylight" or "Light" => Daylight,
        _ => systemIsDark ? Obsidian : Daylight
    };

    public static string CycleNext(string? current, bool systemIsDark)
    {
        string active = Resolve(current, systemIsDark).Name;
        return active switch
        {
            "Obsidian" => "Aurora",
            "Aurora" => "OLED",
            "OLED" => "Daylight",
            _ => "Obsidian"
        };
    }
}
