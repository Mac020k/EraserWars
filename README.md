<p align="center">
  <img src="docs/images/banner.jpg" alt="Four Eraser Wars characters, each holding an eraser, above the title 消しピンウォーズ" width="100%">
</p>

# Eraser Wars (消しピンウォーズ)

**Flick your eraser. Knock your friends off the desk. Be the last one left.**

In Japanese classrooms, kids play *keshi-pin* at recess: put your erasers on a desk and flick them until someone's falls off.
Eraser Wars turns that game into a party game for 2 to 4 players, with characters and cards.

> 平成の教室で遊んだ「消しピン」を、キャラとカードで戦うパーティゲームにしました。

![A match in progress. Colored erasers sit on a school desk, and the current player holds three cards.](docs/images/match.jpg)

## How to play

![Drag back from your eraser, release while the swinging arrow points at a rival, and knock them off the desk. Each fall costs one stock.](docs/images/how-to-flick.svg)

1. Play a card if you want to. You can play one per turn.
2. Drag back and release to flick your eraser.
3. Pass the mouse to the next player.

Everyone starts with three stocks, which are your lives.
A big flick can clear the desk, but it is harder to aim and can send you over the edge too.

There is also a points mode. It lasts eight rounds, and you score by knocking rivals off.

## Pick a character

Each character brings their own eraser, and each eraser handles differently.
These four are unlocked from the start.

| <img src="Assets/Art/Characters/Faces/char_face_00_akaboshi.png" width="150" alt="Akaboshi"> | <img src="Assets/Art/Characters/Faces/char_face_01_todoroki.png" width="150" alt="Todoroki"> | <img src="Assets/Art/Characters/Faces/char_face_02_minazuki.png" width="150" alt="Minazuki"> | <img src="Assets/Art/Characters/Faces/char_face_03_hanasaki.png" width="150" alt="Hanasaki"> |
| :---: | :---: | :---: | :---: |
| **Akaboshi** (赤星) | **Todoroki** (轟) | **Minazuki** (水無月) | **Hanasaki** (花咲) |
| Hot-blooded, with an all-round eraser | Slow and heavy, and hits the hardest | Plans every shot with a small, light eraser | Holds her ground with a grippy eraser |

## Build a deck

![The six card families: Spirit, Homework, Seat swap, Stationery, Cover, and Signature.](docs/images/card-families.png)

Before a match, you build a small deck from things you would find at school.
Make your eraser heavier, swap places with a rival, put up a ruler as a wall, or have the teacher cut a rival's turn short.
Signature cards belong to one character.

## Where the game is now

Eraser Wars is in development by one person.
The plan is a free Steam release for Windows in August 2027, with paid DLC.

| You can try | Still to come |
| --- | --- |
| Matches for 2 or 4 players who share one PC | Online matches |
| Stock mode and points mode | Ranked mode |
| Deck building, and a collection of 20 characters and 54 cards | Story mode |
| Mouse and gamepad controls | English menus (the game is in Japanese for now) |

## Try it

There is no download yet, so you run the game from the Unity Editor.
You need Windows 10 or 11, [Git LFS](https://git-lfs.com/), and Unity `6000.6.9f1`.

1. Get the project.

   ```powershell
   git lfs install
   git clone https://github.com/Mac020k/EraserWars.git
   ```

2. Open the `EraserWars` folder in Unity Hub.
3. Open `Assets/Scenes/Classroom_Casual.unity` and press **Play**.
4. Choose **ローカルプレイ** (Local play), then press **つぎへ** (Next) through the rules and characters.
5. Press **マッチ開始** (Start match).

| Action | Mouse and keyboard | Gamepad |
| --- | --- | --- |
| Flick | Drag with the left button, then release | Aim with the left stick, hold a trigger, then release it |
| Pass | Space | East button (B or Circle) |
| Turn the camera | Drag with the right button | |
| View from above | Tab | |

## For developers

- The [developer guide](docs/developer-guide.md) covers the code layout, systems, tests, and builds.
- The [design documents](docs/00_index.md) cover the rules, characters, research, and roadmap, in Japanese.
