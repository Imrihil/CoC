# Bot arena

Whole games between two bot brains, without the UI. Used to measure bot
changes: every pair of games shares a seed and swaps the brains between
the first two seated colors, so map and civilization luck cancel out.

## Running

From the repository root:

```
dotnet run --project tools/BotArena -c Release -- HeuristicBrain5 HeuristicBrain4 10 1000
```

Arguments: `<brainA> <brainB> <pairs> <seed0> [players]`

- Brains are named by class: `HeuristicBrain` (classic), `HeuristicBrain2`
  (new), `HeuristicBrain3` (planning), `HeuristicBrain4` (strategic),
  `HeuristicBrain5` (master).
- `pairs` — each pair is two games (same seed, colors swapped), so
  `10` means 20 games. Seeds run from `seed0` upwards.
- `players` — defaults to 2. With more players the remaining colors play
  the classic brain, and only the first two colors are compared.

`PARALLEL` says how many games are played at once (1 where not set). The
planning and the strategic brain stop thinking by the clock, so they are
weaker on a loaded machine: compare them with few games at once. The
master brain counts the tables it weighs, so it plays the same on any
load (as long as its clock of 5 s does not run out).

## Variants of the master brain

Changes in brackets after the name make a variant of the master brain, to
be played against it as it is:

```
dotnet run --project tools/BotArena -c Release -- "HeuristicBrain5[Cities*1.5,ActionLeft=1.2]" HeuristicBrain5 48 1000
```

- `Feature*x` multiplies a weight, `Feature=early/late` sets it (the names
  are those of `HeuristicBrain5.Feature`).
- `ActionLeft`, `Budget`, `Patience`, `Width`, `AlikeKept`, `Samples`,
  `Chancers` set the search.
- `Rollouts` (0: off), `Foresight` and `Horizon` try the turn after for the
  best of the plans; `SpoilToll` is what a second activation must be worth.
- `file=path` takes the weights from a file the tuner wrote.

Two brains with the same settings play the same games, so the difference
between them is exactly zero and every change in the result comes from
the change tried.

## Tuning the weights by play

```
dotnet run --project tools/BotArena -c Release -- tune <rounds> <file> [budget] [pairs] [seed0]
```

Each round nudges all weights up or down at random, plays the two sets
against each other and moves every weight a little the way of the winner.
The file is written after every round and is read to go on from.

## Tuning without recompiling

The `TUNE` environment variable overrides static numeric fields of
`HeuristicBrain2`/`3`/`4`/`5` for one run:

```
TUNE="PosPressure=0.6" dotnet run --project tools/BotArena -- HeuristicBrain3 HeuristicBrain2 10 1000
```

(PowerShell: `$env:TUNE="PosPressure=0.6"; dotnet run ...`)

A name that is no static field of those classes (constants included) stops the run.

## Reading the output

One line per game, then:

- `pair diff mean` — average point difference per pair with its standard
  deviation, standard error and 95% confidence interval. This is the
  number to trust; a difference whose interval includes zero is undecided.
- `wins`, `points/game`, `diff` and `total` — win rate, average points of
  each brain, their difference and their sum. Watch the sum as well as the
  difference: an offensive brain can lower the total while winning more.
- per brain: what its points are of, its cities and advances, how long it
  thought, and how many turns it ended with an action in hand although one
  would have brought something (`ended with work left`, to be kept at 0),
  how many it let pass whole (`with no action taken`; of those, `an action
  was possible in` is to be kept at 0), and how often it made each kind of
  move. The last lines count the objectives met, by goal, and the wonders
  raised.
- `IDLE seed …` — every turn the master brain let pass whole, with what the
  table held then and every move that would have taken an action.
- With `TRACE=1` every move is written out, and at the start of each age what
  each color has.

A game that did not finish is reported with a line starting `FAILED seed`.
