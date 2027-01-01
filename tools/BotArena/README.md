# Bot arena

Whole games between two bot brains, without the UI. Used to measure bot
changes: every pair of games shares a seed and swaps the brains between
the first two seated colors, so map and civilization luck cancel out.

## Running

From the repository root:

```
dotnet run --project tools/BotArena -c Release -- ThinkingBrain QuickBrain 10 1000
```

Arguments: `<brainA> <brainB> <pairs> <seed0> [players]`

- Brains are named by class: `QuickBrain` (the quick bot), `ThinkingBrain`
  (the thinking one) and `CourtBrain` (the court one).
- `pairs` — each pair is two games (same seed, colors swapped), so
  `10` means 20 games. Seeds run from `seed0` upwards.
- `players` — defaults to 2. With more players the remaining colors play
  the quick brain, and only the first two colors are compared.

`PARALLEL` says how many games are played at once (1 where not set). The
thinking brain counts the tables it weighs, so it plays the same on any
load (as long as its clock of 5 s does not run out).

## Variants of the court brain

Changes in brackets after the name make a variant of the court brain, the
one under work (the thinking brain is frozen and serves as the measure):

```
dotnet run --project tools/BotArena -c Release -- "CourtBrain[Cities*1.5,ActionLeft=1.2]" CourtBrain 48 1000
```

- `Feature*x` multiplies a weight, `Feature=early/late` sets it (the names
  are those of `CourtBrain.Feature`).
- `ActionLeft`, `Budget`, `Patience`, `Width`, `AlikeKept`, `Samples`,
  `Chancers` set the search.
- `Rollouts` (0: off), `Foresight` and `Horizon` try the turn after for the
  best of the plans.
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

## Tuning the weights a group at a time

```
dotnet run --project tools/BotArena -c Release -- breed <generations> <file> [budget] [tries] [pairs] [seed0]
```

The cross entropy method over some twenty multipliers, one for each group of
weights (cities, advances, goals and so on). Each generation plays `tries`
sets of weights against the thinking brain on the same maps and draws the
next ones around the best quarter; what is sought is points, with the margin
counting half as much. One line per generation and one with the multipliers;
the middle set is written to the file in the form `tune` uses. A budget of
300 plays about two points weaker than the full one and roughly twice as
fast, which is enough to tune at. Generations play different maps, so their
points cannot be compared.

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
  move. Further lines give the points each kind of move has brought (and
  taken off the others), the cards and stores left at the end, and count the
  objectives left in hand and those met, by goal, and the wonders raised.
- `IDLE seed …` — every turn a searching brain let pass whole, with what the
  table held then and every move that would have taken an action.
- With `TRACE=1` every move is written out, and at the start of each age what
  each color has; `SOURED seed …` names the moves that cost a city its mood.

A game that did not finish is reported with a line starting `FAILED seed`.
