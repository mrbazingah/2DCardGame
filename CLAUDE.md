# Skit Gubbe

A 2D card game in Unity 6000.3.14f1, based on the Swedish card game. The Unity project is in `Card Game/`.
Singleplayer against an AI is finished. **We are now adding 2 player multiplayer with Netcode for GameObjects (NGO).**

## Working with me

- I tried multiplayer before and got nowhere because I relied too much on AI. Explain why things work, go one step at a time, and let me test before moving on.
- Put new scripts in a folder that fits, e.g. `Scripts/Network/<Area>/`. Create the folder if it's missing.
- Avoid merge conflicts: fetch and merge `main` before starting and check again before pushing. Don't move or rename files unless I ask.
- My prop hunt game is the reference for netcode: https://github.com/mrbazingah/3DMultiplayer
- Say clearly what has been tested in Unity and what hasn't.

## Code style

- No `private` keyword, `[SerializeField]` fields with `[Header]`s, `#region` in longer scripts.
- Early returns on one line: `if (!IsServer) { return; }`
- Getter methods such as `GetHandCount()`, and `Instance` for singletons.
- RPCs use `[Rpc(SendTo.Server)]` with names ending in `ServerRpc`, or `[Rpc(SendTo.Everyone)]` / `[Rpc(SendTo.Owner)]` ending in `Rpc`.
- Subscribe in `OnNetworkSpawn`, apply the current value once, unsubscribe in `OnNetworkDespawn`.
- Managers are prefabs in `Prefabs/Skit Gubbe/`, with the network ones in its `Network/` folder.

## Multiplayer design

- **The host owns the real game state** as plain C# data and is the only one running the rules and using `Random`.
- **Clients only send requests.** The host checks every one, including who sent it (`rpcParams.Receive.SenderClientId`). Any client can call a `SendTo.Server` RPC by default.
- **Cards are ints from 0 to 51**, in the same order as `cardSprites` in `CardGenerator`. The value is `id % 13 + 1`, except aces, which are 14.
- **Hands are secret.** Never put one in something everyone can read. The host can read every hand, so only show one if `IsOwner`.
- Nobody may see the values of the under side cards, not even their owner. Only send the count.
- Change scenes for everyone with `NetworkManager.SceneManager.LoadScene`.
- `RequireOwnership` is deprecated. Use `InvokePermission = RpcInvokePermission.Owner`.

### Scripts in `Scripts/Network/`

| Script | Job |
|---|---|
| `Connection/ConnectionManager` | Host, join and leave. Persists between scenes together with NetworkManager, RelayManager and the loading and error panels, which must stay its children. |
| `Connection/RelayManager` | Unity Relay and the room code |
| `Menu/MenuUIManager` | Host and join panels in the Start Scene |
| `Lobby/LobbyManager` | Player list, ready check, host only settings, start |
| `Lobby/LobbyPlayerProfile` | One row in the lobby's player list. Not networked. |
| `Lobby/MatchSettings` | The lobby settings, kept for the game scene. Only valid on the host. |
| `Player/NetworkPlayer` | What clients may know about one player. The host updates it with `SetCards`. NGO spawns one per client in the lobby, and it follows them into the game scene. |
| `Game/NetworkGameManager` | Connects the rules to the network. Clients send requests, the host asks the rules and sends the new state with `SendState`. Also input, buttons, sounds and the win menu. |
| `Game/PlayerDisplay` | Draws one player's cards. Only gets what may be shown. Not networked. |
| `Game/TableDisplay` | Draws the pile and the deck. Not networked. |
| `Game/CardDisplay` | One card on screen: sprite, sliding, hover, darkening. Not networked. |

The rules are in `Scripts/Rules/SkitGubbeGame.cs`, plain C# in its own assembly. The tests are in `Rules/Tests/` and run in the Test Runner under EditMode.

Movement, hover, darkening and sounds are only local. Never send positions over the network.

The joining player's own card moves to the pile before the host has answered (`predictedCard` in `NetworkGameManager`). It is only for looks: the host still decides, and answers with `ShowMoveRpc` or `RefuseCardRpc`. New cards, chance cards and under side cards can't be predicted, since only the host knows them.

### Statistics

`Settings/Statistics.cs` saves wins, losses and win streaks in `PlayerPrefs`, separately for singleplayer and multiplayer. Each player saves their own result when there is a winner, so a match that someone leaves doesn't count. Two windows on one computer share the same save, so both results are added to the same numbers.

### Web build

- `RelayManager` uses WebSockets (`wss`) in web builds and `dtls` otherwise. Players on web and computer can play together.
- The Copy button uses `Plugins/WebGL/Clipboard.jslib`, because Unity's own clipboard doesn't reach the browser's.
- Put `HideOnWeb` on anything that can't work in a browser, like the quit buttons.

### Flow

Start Scene → host or join with a code → Multiplayer Lobby Scene → everyone presses ready, the host too → the host presses start → Multiplayer Scene → rematch, or back to the lobby with the same room and settings.

## Status

A whole match works, from the menu through Relay and the lobby to a rematch. Tested with two windows on one computer.

- [x] Connecting through Relay, and the lobby with profiles, ready, settings, start and leave
- [x] Game rules in plain C#, with tests
- [x] Dealing, playing, pick up, discard, chance card, end turn, side cards and winning
- [x] The swap phase, rematch, back to the lobby after a match, and a player leaving mid game
- [x] Sliding cards, hover, darkened unplayable cards, sounds and names

The web build is tested in a browser as host, against the editor over both `wss` and `dtls`.

Not tested yet: two separate computers, a crash or lost internet, two browsers against each other, and a Windows build.

Ideas, none of them started:
- [ ] A text that shows whose turn it is
- [ ] A cancel button while joining, and a message sooner than after 30 seconds when the opponent loses connection
- [ ] A turn timer

## Game rules

`SkitGubbeGame.cs` is the source of truth for multiplayer, and `PlayerHand.cs` for singleplayer. `SimGame.cs` in the machine learning folder is simplified: it has no suits, doesn't let you choose your card, and allows winning on a 2, 10 or ace.

- **Setup:** each player gets 3 face down under side cards, 3 face up over side cards and a hand (3 cards by default, set in the lobby). Before the start, hand cards can be swapped with over side cards. The player with the lowest hand card that isn't a 2 or 10 begins.
- **Playing:** a card must be equal to or higher than the top of the pile. 2 and 10 can always be played.
- **2:** play again.
- **10, or four of the same value in a row:** the pile is discarded, and you play again.
- **Several of the same value:** if your hand has more of the value you just played, you can play those too or end your turn.
- **Drawing:** after playing, refill your hand from the deck up to the hand size, also after a 2, a 10 or four of a kind. You never play from the side cards while the deck has cards.
- **Nothing playable:** the card you pick goes on the pile, you take the whole pile, and your turn ends.
- **Chance card (lobby setting):** with nothing playable in hand, you can play a random card from the deck instead. If it can't be played, you take the pile.
- **Hand empty:** play from the over side cards, then the under side cards, which are played blind.
- **Winning:** get rid of all your cards. If the last one is a 2, 10 or ace, you take the pile instead.

## Known issues

- In a web build, the match can freeze for both players if the host switches to another tab, since browsers slow down tabs that aren't visible.
- In `GameManager.NextTurn`, `value != 10 || value != 2` is always true. It should be `&&`.
