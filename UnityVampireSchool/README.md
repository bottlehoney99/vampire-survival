# Arcane Single Duel

Unity 2D single-player card battler prototype against an AI opponent.

## Run

1. Open this folder as a Unity project: `UnityVampireSchool`
2. Open any scene or create a new empty scene.
3. Press Play. The game bootstraps itself at runtime.

## Controls

- Click a card in your hand to play it.
- Use mana efficiently, then press `END TURN`.
- The AI draws, evaluates its hand, and plays cards automatically.
- Press `RESTART` on the result screen to play again.

## Generated Image Assets

The newest card-battle art under `Assets/Resources/Sprites` was generated for this project and applied at runtime:

- `battle_board.png`
- `card_art_atlas.png`

`card_art_atlas.png` is sliced in code into six spell card illustrations:

- Star Blade
- Crimson Ward
- Moon Bloom
- Storm Raven
- Ember Dragon
- Crystal Eclipse

Older survivor prototype art remains in the project for reference, but the runtime entry point is now `Assets/Scripts/ArcaneCardBattleGame.cs`.
