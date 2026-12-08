# Translating PadPeek

PadPeek speaks English, Italiano, Français, Español, Deutsch, 简体中文, 日本語 and Русский.
Every translation can be improved, and new languages are welcome. You don't need to know C#.

## Report a mistake (no account setup, two minutes)

Open a **[translation issue](https://github.com/Yurcek/PadPeek/issues/new?template=translation.yml)**, pick the
language, paste the wrong text and write what it should say. A screenshot helps but isn't required.

## Fix it yourself

All the text lives in one JSON file per language:

```
src/PadPeek/Lang/
  en.json       ← English, the reference
  it.json  fr.json  es.json  de.json  zh-Hans.json  ja.json  ru.json
```

1. Open your language's file on GitHub and click the ✏️ **Edit** button. GitHub forks the repository for you.
2. Change the text on the right of the colon. **Never change the key** on the left.
3. Click **Commit changes → Propose changes** and open the pull request.

### Rules for strings

| You see | What it means |
| --- | --- |
| `{0}`, `{1}` | Replaced by a value (a name, a number, a time). Keep every one; you can move it. |
| `{0:0.0}`, `{1:00}` | Same, with a number format. Copy it exactly. |
| `\n` | Line break. |
| `\"` | A quote character inside the text. |
| `.one` / `.few` / `.many` / `.other` | Plural forms, e.g. `"opt.seconds.one": "{0} second"`. Use the forms your language needs ([CLDR rules](https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html)); `.other` is always the fallback. |
| `fmt.date`, `fmt.dateShort` | A [.NET date format](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings) such as `d MMMM yyyy`. |
| Keys starting with `_` | Notes, ignored by the app. |

Keep the tone short and plain, like Windows itself. Product names (PadPeek, DualSense, DualShock, Steam,
Bluetooth, USB) are not translated.

A missing string isn't an error: the app shows the English text for it, so partial translations are fine.

### Check your work

On Windows, from the repository folder:

```powershell
pwsh tools/check-translations.ps1 -Language fr
```

It lists missing keys, unknown keys and placeholders that don't match English. To see the result in the app,
build it (`dotnet run --project src/PadPeek`) and pick the language in **Settings → Language**: it switches
instantly, no restart needed.

## Add a new language

1. Copy `src/PadPeek/Lang/en.json` to `src/PadPeek/Lang/<code>.json`, where `<code>` is the language tag
   (`pt-BR`, `ko`, `pl`, …), and translate it.
2. Add the language to the list in [`src/PadPeek/Services/Loc.cs`](src/PadPeek/Services/Loc.cs)
   (`Languages`, with its name written in that language). If it has plural rules other than
   "one / other", add them to `Category()` in the same file.
3. Optional: if [Inno Setup](https://jrsoftware.org/isinfo.php) ships a `.isl` file for it, add it to
   `[Languages]` in [`installer/PadPeek.iss`](installer/PadPeek.iss) together with the three
   `[CustomMessages]` lines.

Not comfortable with step 2 or 3? Send just the JSON file and say so in the pull request: a maintainer will
wire it up.

Thank you for helping! 💙
