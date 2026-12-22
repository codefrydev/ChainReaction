namespace ChainReaction.Model
{
    /// <summary>
    /// A match in progress, with no UI. The game page animates it one wave at a time;
    /// tests and level tuning run it at full speed.
    /// </summary>
    public class MatchState
    {
        private readonly HashSet<string> played = [];
        private List<Cell> wave = [];
        private int chain;

        public int Rows { get; }
        public int Columns { get; }
        public List<List<Cell>> Grid { get; private set; }

        /// <summary>All players in setup order. <see cref="Live"/> holds the same objects in turn order.</summary>
        public List<Player> Players { get; }
        public List<Player> Live { get; private set; }

        /// <summary>First knocked out comes first.</summary>
        public List<Player> Eliminated { get; private set; } = [];

        public int CurrentIndex { get; private set; }
        public int TotalMoves { get; private set; }
        public int Round { get; private set; } = 1;

        /// <summary>Longest chain, in waves, set off by a human.</summary>
        public int BiggestChain { get; private set; }

        public Player Current => Live[CurrentIndex];
        public bool EveryonePlayed => played.Count >= Players.Count;
        public bool HasPendingWave => wave.Count > 0;
        public bool IsOver => EveryonePlayed && Live.Count == 1;

        /// <summary>The only human in a match against bots, otherwise null.</summary>
        public Player? SoloHuman { get; }

        public MatchState(int rows, int columns, IEnumerable<Player> players, Random rng)
        {
            Rows = rows;
            Columns = columns;
            Grid = BoardRules.CreateGrid(rows, columns);
            Players = NormalizeNames(players.Select(p => p.Clone()).ToList());
            foreach (var p in Players)
            {
                p.CellCount = p.OrbCount = p.MovesMade = 0;
                p.IsEliminated = false;
            }

            Live = [.. Players];
            for (int i = Live.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (Live[i], Live[j]) = (Live[j], Live[i]);
            }

            var humans = Players.Where(p => !p.IsBot).ToList();
            SoloHuman = humans.Count == 1 && Players.Count > 1 ? humans[0] : null;
        }

        /// <summary>Cells store their owner's name, so names must be present and unique.</summary>
        private static List<Player> NormalizeNames(List<Player> players)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < players.Count; i++)
            {
                var name = string.IsNullOrWhiteSpace(players[i].Name) ? $"Player {i + 1}" : players[i].Name.Trim();
                var unique = name;
                for (int n = 2; !used.Add(unique); n++) unique = $"{name} ({n})";
                players[i].Name = unique;
            }
            return players;
        }

        /// <summary>Puts orbs on the board before the first turn. Every player must get some.</summary>
        public void SetOpening(IEnumerable<(int Row, int Col, int Count, int PlayerIndex)> orbs)
        {
            foreach (var (r, c, count, index) in orbs)
            {
                var player = Players[index];
                var cell = Grid[r][c];
                cell.CurrentCount = Math.Min(count, cell.Capacity);
                cell.Name = player.Name;
                cell.Color = player.ColorFormed();
                played.Add(player.Name);
            }
            RefreshStats();
        }

        /// <summary>Places the current player's orb. Returns false if the cell is not theirs to use.</summary>
        public bool Place(Cell cell)
        {
            if (HasPendingWave || IsOver || !cell.IsAvailableFor(Current.Name)) return false;
            TotalMoves++;
            Current.MovesMade++;
            played.Add(Current.Name);
            chain = 0;
            wave = BoardRules.PlaceOrb(cell, Current.Name, Current.ColorFormed());
            RefreshStats();
            return true;
        }

        /// <summary>Resolves one wave and returns its number in the chain (1 for the first).</summary>
        public int ResolveNextWave()
        {
            if (!HasPendingWave) return chain;
            chain++;
            wave = BoardRules.ResolveWave(Grid, wave, Current.Name, Current.ColorFormed());
            if (!Current.IsBot) BiggestChain = Math.Max(BiggestChain, chain);
            // A full board owned by one player would explode forever.
            if (EveryonePlayed && BoardRules.OnlyOneOwnerLeft(Grid)) wave = [];
            RefreshStats();
            return chain;
        }

        /// <summary>Removes knocked-out players and passes the turn. Returns who was knocked out.</summary>
        public List<Player> EndTurn()
        {
            var out_ = new List<Player>();
            var mover = Current;
            if (EveryonePlayed)
            {
                out_ = Live.Where(p => p.OrbCount == 0).ToList();
                foreach (var p in out_) p.IsEliminated = true;
                Eliminated.AddRange(out_);
                Live = Live.Where(p => !p.IsEliminated).ToList();
                CurrentIndex = Math.Max(0, Live.IndexOf(mover));
            }

            if (!IsOver)
            {
                CurrentIndex = (CurrentIndex + 1) % Live.Count;
                if (CurrentIndex == 0) Round++;
            }
            return out_;
        }

        /// <summary>Plays a whole turn at once.</summary>
        public bool PlayTurn(Cell cell)
        {
            if (!Place(cell)) return false;
            while (HasPendingWave) ResolveNextWave();
            EndTurn();
            return true;
        }

        public GameSnapshot Capture() => new(
            BoardRules.CloneGrid(Grid),
            Live.Select(p => p.Name).ToList(),
            Eliminated.Select(p => p.Name).ToList(),
            Players.ToDictionary(p => p.Name, p => p.MovesMade),
            [.. played],
            CurrentIndex, TotalMoves, Round, BiggestChain);

        public void Restore(GameSnapshot s)
        {
            var byName = Players.ToDictionary(p => p.Name);
            Grid = BoardRules.CloneGrid(s.Grid);
            Live = s.LiveNames.Select(n => byName[n]).ToList();
            Eliminated = s.EliminatedNames.Select(n => byName[n]).ToList();
            foreach (var p in Players)
            {
                p.MovesMade = s.MovesMade[p.Name];
                p.IsEliminated = Eliminated.Contains(p);
            }
            played.Clear();
            played.UnionWith(s.Played);
            CurrentIndex = s.CurrentIndex;
            TotalMoves = s.TotalMoves;
            Round = s.Round;
            BiggestChain = s.BiggestChain;
            wave = [];
            chain = 0;
            RefreshStats();
        }

        private void RefreshStats()
        {
            foreach (var p in Players) p.CellCount = p.OrbCount = 0;
            var byName = Players.ToDictionary(p => p.Name);
            foreach (var cell in Grid.SelectMany(line => line))
            {
                if (cell.CurrentCount == 0 || !byName.TryGetValue(cell.Name, out var p)) continue;
                p.CellCount++;
                p.OrbCount += cell.CurrentCount;
            }
        }
    }
}
