<p align="center"><img src="docs/kapak-en.png" alt="Wordurak, a desktop vocabulary app that keeps an English word in the corner of a Windows screen" width="100%"></p>

<p align="center"><a href="https://github.com/mustafamelihcetin/wordurak/actions/workflows/test.yml"><img src="https://github.com/mustafamelihcetin/wordurak/actions/workflows/test.yml/badge.svg" alt="Test status"></a></p>

<p align="center"><a href="README.md">Türkçe</a> · <b>English</b></p>

# Wordurak: a quiet vocabulary app for Windows, built for Turkish speakers

Wordurak is a small, free, open source Windows app for learning English vocabulary while you work. One word sits in the corner of your screen. Hover over it when you're curious, answer a short question, and get back to what you were doing. Ignore it and nothing happens.

The name joins *word* and *durak*, Turkish for "stop". Said aloud in English, it's close to "word rack".

**The interface, meanings and notes are in Turkish**, so it's for people whose first language is Turkish.

<p align="center"><img src="docs/tanitim-en.gif" alt="Hovering over the corner word opens a question, a wrong answer is explained, then the right form is shown" width="880"></p>

- **It doesn't nag.** No notifications, streaks or points. It hides during full-screen games and films.
- **It checks your answers.** There is no "I knew it" button to grade yourself with.
- **It teaches from mistakes.** It shows which letter or form went wrong, then the right answer and a note on errors Turkish speakers often make.
- **It stays on your computer.** No network connections, no account, no ads.

## How a word is learned

<p align="center"><img src="docs/adimlar-en.png" alt="Six steps: guess the meaning, build it from letters, type it, use the right form, learn its partner word, recall it weeks later" width="880"></p>

Each word comes back seven times: twice on the first day, then after 1, 3, 7, 14 and 30 days. A wrong answer never moves a word forward; it returns the next day.

Research supports recalling words by typing, seeing the correct answer after a mistake, and spacing practice over days. The order of these steps and the exact intervals are our own choices, and the app itself hasn't been tested in a learning study.

There are 398 words so far, in three groups by frequency, with more on the way. These are not CEFR levels.

## Install

> **Status:** The first release is on its way; there is no download yet. Until then, you can build it yourself with the steps below.

You need 64-bit Windows 10 or 11.

1. Download `Wordurak-win-x64.zip` from [Releases](https://github.com/mustafamelihcetin/wordurak/releases) and unzip it.
2. Move `Wordurak.exe` to a permanent folder and run it. There's no installer and it doesn't need administrator rights.

The app isn't code-signed. SmartScreen may warn you the first time; choose "More info", then "Run anyway" if you downloaded it from this page. Smart App Control, if it's on, may block it completely. We don't recommend turning that protection off for Wordurak.

## Build

You need Windows and the .NET 10 SDK.

```
dotnet test
dotnet publish src/Wordurak -c Release -o artifacts/publish
```

Written in C# and WPF with no runtime NuGet packages.

## License

The code is [MIT](LICENSE). The word data is [CC BY-SA 4.0](data/LICENSE.md) and based on the New General Service List 1.2 by Browne, Culligan and Phillips.
