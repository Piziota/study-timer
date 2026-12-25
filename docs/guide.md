# User guide

- [Time a study session](#time-a-study-session)
- [Say what you worked on](#say-what-you-worked-on)
- [Silence notifications while you study](#silence-notifications-while-you-study)
- [Add time you forgot to track](#add-time-you-forgot-to-track)
- [Read your totals](#read-your-totals)
- [Delete a session](#delete-a-session)
- [Install, update and remove](#install-update-and-remove)
- [Your data](#your-data)
- [If something goes wrong](#if-something-goes-wrong)

## Time a study session

1. Type a subject and what you're working on. Both are optional, and the app remembers your last subject.
2. Select **Start**, or press Enter. The clock is highlighted in yellow while it runs.
3. Select **Pause** for a break and **Resume** to carry on. The highlight turns grey while you're paused.
4. Select **Finish** to save the session.

You can minimise the window. The time also shows in its title, so you can see it by pointing at the app on the taskbar.

Closing the app finishes and saves the session for you.

## Say what you worked on

Each session can have a title, such as "Chapter 4 exercises". It's shown in your list of sessions, with the subject underneath.

- **While you study:** type it in **What are you working on?**, under the subject. You can change it until you select **Finish**.
- **Afterwards:** select the pencil next to a session, change the title or the subject, and select **Save**.

<img src="images/edit-session.png" width="320" alt="The Edit session window, with a title and a subject">

## Silence notifications while you study

While the timer runs, Study Timer turns on Windows' **Do not disturb**. It turns it off again when you pause, finish or close the app. Notifications that arrive in the meantime aren't lost: they wait in the notification centre, which you open with Windows key + N.

- **To keep your notifications,** untick **Do not disturb while the timer runs**. The app remembers your choice.
- **Some notifications can still appear.** Windows lets through the calls, reminders and apps you allow. To change them, open Windows Settings and go to **System > Notifications > Set priority notifications**.
- **If you had already turned on Do not disturb yourself,** the app leaves it on.
- **If the app or the PC stops while the timer runs,** Do not disturb stays on until you open Study Timer again or turn it off yourself.

If you don't see the tick box, your version of Windows doesn't let the app control Do not disturb.

## Add time you forgot to track

<img src="images/add-missed-time.png" width="320" alt="The Add missed time window, with 45 minutes entered">

1. Select **Add missed time**, above your sessions.
2. Enter how long you studied. If you've only just finished, that's all you need.
3. If it was earlier, change the day and the time you finished.
4. Add a subject and what you worked on, if you like.
5. Select **Add time**.

If the timer is already running, the finish time is filled in with the moment you started it, so the two don't overlap.

You can add up to 24 hours at a time. The app doesn't check for overlaps with other sessions, so take care not to add the same time twice.

## Read your totals

- **Today** and **Last 7 days** include the session in progress.
- The chart shows the last 7 days, with today on the right. Point at a day to see its total.
- A session that runs past midnight is split between the two days.
- Time the PC spends asleep isn't counted, even if the timer was running.

## Delete a session

Select the cross next to a session and confirm. This can't be undone.

## Install, update and remove

<img src="images/setup.png" width="360" alt="The installer, with tick boxes for the Start menu, the desktop and the taskbar">

**Install:** open `StudyTimerSetup.exe` from the [latest release](../../../releases/latest), choose where to add the app and select **Install and open**. Only the app itself can ask to be on the taskbar, so Windows asks you to confirm once it has opened. Windows only allows this for apps in the Start menu, so ticking Taskbar ticks Start menu too.

**Update:** close Study Timer, then open the new `StudyTimerSetup.exe`. Your history is kept.

**Remove:** open Windows Settings, go to **Apps > Installed apps**, find Study Timer and choose **Uninstall**. Your history is kept. If the icon stays on the taskbar, right-click it and choose **Unpin from taskbar**.

## Your data

Your history is in one file:

```
%APPDATA%\StudyTimer\sessions.csv
```

Paste `%APPDATA%\StudyTimer` into File Explorer's address bar to open the folder.

| Column | Meaning | Example |
| --- | --- | --- |
| `start` | When the session started, in local time | `2026-12-24T18:05:00` |
| `seconds` | How long you studied, without pauses | `2700` |
| `subject` | What you studied; can be empty | `"Biology"` |
| `title` | What you worked on; can be empty | `"Chapter 4 exercises"` |

- **Back it up** or move it to another PC by copying the file while the app is closed.
- **Open it in Excel** if you like, but close it there before you finish a session. Excel locks the file.
- **Don't go back to version 1.1.0 or older** with the same file. Those versions don't know about titles and mix them into the subject.
- **Erase everything** by deleting the folder while the app is closed.
- **Keep it somewhere else** by passing a folder to the app, for example in a shortcut: `StudyTimer.exe "D:\My study log"`.

## If something goes wrong

**"Windows protected your PC"**
The app isn't code-signed. Choose **More info**, then **Run anyway**.

**The app takes several seconds to open the first time**
That's most likely Windows scanning a program it hasn't seen before. After that it opens in about a second.

**"Your session wasn't saved"**
Another program, usually Excel, has `sessions.csv` open. Close it there and select **Finish** again. Your time is still on the clock.

**"Study Timer is already open"**
Look for it on the taskbar. Only one copy can use the same history at a time.

**"Windows didn't let Study Timer add itself to the taskbar"**
Some versions and settings of Windows don't allow it. With the app open, right-click its icon on the taskbar and choose **Pin to taskbar**.

**The PC crashed or lost power while the timer was running**
Open the app again. The session is in your list, missing 10 seconds or so at most.

**"Study Timer wasn't installed"**
Close Study Timer if it's open, then try again.
