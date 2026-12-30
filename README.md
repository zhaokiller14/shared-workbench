# Shared Workbench

A small two-player remote assistance demo in Unity. An **Expert** guides a **Technician** through a task, and the demo measures how grabbing an object feels as the network gets worse.



https://github.com/user-attachments/assets/4e47cda7-d2ee-4fa4-a880-4a1d984b2f93


The video shows one grab on each setting. With the bad network and instant feedback off, the block took 718 ms to react, which is slower than the average below. With instant feedback on, it took 2 ms.

| Expert (host) | Technician (client) |
|---|---|
| ![The Expert sees colored outlines and points at one of them](Docs/expert.png) | ![The Technician sees grey outlines and carries the green block](Docs/technician.png) |

There are four colored blocks and four outlines. Only the Expert sees which block goes where, and only the Technician can move the blocks, so they have to work together. The Expert can point at a spot with a marker that both players see for three seconds.

## Results

Average grab delay over 20 grabs for each row, in milliseconds:

| Network | Instant feedback | Round trip | Block reacts | Server confirms | Slowest confirmation |
|---|---|---:|---:|---:|---:|
| Good | off | 52 | 60 | 60 | 78 |
| Good | on | 52 | **7** | 62 | 90 |
| Average | off | 136 | 164 | 164 | 377 |
| Average | on | 133 | **6** | 146 | 168 |
| Bad | off | 337 | 415 | 414 | 838 |
| Bad | on | 333 | **6** | 440 | 1366 |

- **Block reacts** is the time from the click until the block responds. This is the delay the player feels.
- **Server confirms** is the time from the click until the server's answer arrives.

Instant feedback does not make the network faster. It hides the wait: on the bad network, the block reacts in 6 ms instead of 415 ms. The price is that the player sometimes sees a grab that the server then refuses, and the block has to snap back.

The slowest confirmations are far above the average on the bad network. Requests are sent reliably, so a lost packet is sent again and shows up as one very late answer, not a missing one.

All 120 grabs are in [Docs/grab-delays.csv](Docs/grab-delays.csv).

### How it was measured

- Both players ran on one laptop at 60 frames per second, with the bad network simulated by Unity's Network Simulator on the Technician's side only:

  | Network | Delay each way | Jitter | Packet loss |
  |---|---:|---:|---:|
  | Good | 10 ms | 1 ms | 0% |
  | Average | 50 ms | 10 ms | 1% |
  | Bad | 150 ms | 40 ms | 5% |

- A script made the grabs, using the same code path as a mouse click. The six settings were measured in two passes of 10 grabs, the second in reverse order, after a warm-up that was not counted.
- Times are measured inside the game, so they leave out the mouse and the screen.
- The round trip is measured by the demo's own ping. The transport's built-in number only updates while reliable data is being sent, so it freezes when the player stands still.

## How a grab works

```mermaid
sequenceDiagram
    participant T as Technician (client)
    participant S as Expert (host and server)
    T->>T: Click. With instant feedback on, the block lights up and follows the hand
    T->>S: Request to grab
    S->>S: Is it free, not placed yet, and in reach?
    alt Yes
        S->>T: Granted, and the Technician now owns the block
        T->>S: Block position, while carrying
        T->>S: Request to drop
        S->>S: Is it on the right outline?
        S->>T: Snaps into place, or lands where it was dropped
    else No
        S->>T: Refused
        T->>T: Block snaps back to its real position
    end
```

| What is shared | How | Who decides |
|---|---|---|
| Player position and view | NetworkTransform | The player |
| Block position | NetworkTransform | Whoever holds it, otherwise the server |
| Who holds a block, and whether it is placed | NetworkVariable | The server |
| Number of placed blocks | NetworkVariable | The server |
| Grab, drop and marker | RPC | The player asks. For grabs and drops, the server decides |
| Which block goes where | Never sent | The server |

## Why the server decides

Because of the delay, two players can both see the same block as free and click it at nearly the same moment. If each computer decided for itself, both would think they were holding it. One place has to choose, so the first request to reach the server wins and the other is refused.

This is also why instant feedback only moves what the player sees on their own screen. The real block does not move until the server agrees, so a refused grab leaves nothing to undo for anyone else.

## What was tested

| Case | Result |
|---|---|
| Both players grab the same block, 10 rounds, taking turns to click first | Exactly one player got it every time |
| The Technician leaves while holding a block | The block drops and can be grabbed again |
| The Technician's connection freezes while holding a block | The server frees the block after about 10 seconds |
| A player joins late | They see the real positions, placed blocks and count |
| The server refuses a grab on the bad network | The block snaps back to its real position |

In the real task the Expert cannot grab. For the first and last cases, this was switched on with the `expertCanGrab` setting on the player prefab.

## Try it

You need Unity 6000.3.31f1.

1. Open the project and the scene `Assets/Scenes/Workbench.unity`.
2. Choose the **2 Players** scenario next to the Play button, and press Play.
3. Click **Host** in one window and **Join** in the other.

| Control | Action |
|---|---|
| WASD and mouse | Move and look |
| Left click | Grab or drop a block (Technician) |
| Right click | Show the marker (Expert) |
| Tab | Free the mouse to use the panels |

To make a standalone build, tick **Development Build**. Unity leaves the network simulator out of release builds.

Built with Netcode for GameObjects 2.14, Unity Transport, Multiplayer Tools and Multiplayer Play Mode.

## Limits and next step

This is a simulated network on one laptop, and delay is only one part of how an experience feels.

Next, I would run it on a Quest 3 and ask people to rate how it feels, to compare their ratings with these measurements.
