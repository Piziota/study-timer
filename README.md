# Study Timer

A small Windows app that tracks how long you study.

<img src="docs/screenshot.png" width="405" alt="Study Timer running, with today's total, a seven-day chart and a list of past sessions">

- Start, pause and finish a session, with an optional subject.
- See today's total, the last 7 days, and every past session.
- Pauses and time the PC spends asleep aren't counted.
- Studying past midnight counts towards both days.
- Closing the app saves the session. After a crash or power cut, all but the last 10 seconds or so comes back the next time you open it.

## Install

Download `StudyTimer.exe` from the [latest release](../../releases/latest) and open it. It needs Windows 10 or 11 and nothing else.

The app isn't code-signed, so Windows may show "Windows protected your PC" the first time. Choose **More info**, then **Run anyway**, or build it yourself as described below.

## Your data

Everything stays on your PC, in `%APPDATA%\StudyTimer\sessions.csv`. You can open that file in Excel, but close it there before you finish a session, because Excel locks it.

To keep your history in another folder, pass that folder to the app: `StudyTimer.exe "D:\My study log"`.

## Build

Run `build.cmd`. It runs the tests and creates `dist\StudyTimer.exe` using the C# compiler that is part of Windows, so there is nothing to install.
