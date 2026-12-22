namespace ChainReaction.Model
{
    /// <summary>
    /// The explosion rules, shared by the live match and the bots so both always agree.
    /// </summary>
    public static class BoardRules
    {
        public static int Capacity(int r, int c, int rows, int cols)
        {
            bool edgeRow = r == 0 || r == rows - 1;
            bool edgeCol = c == 0 || c == cols - 1;
            if (edgeRow && edgeCol) return 1;
            return edgeRow || edgeCol ? 2 : 3;
        }

        public static List<List<Cell>> CreateGrid(int rows, int cols)
        {
            var grid = new List<List<Cell>>(rows);
            for (int r = 0; r < rows; r++)
            {
                var line = new List<Cell>(cols);
                for (int c = 0; c < cols; c++)
                {
                    line.Add(new Cell { X = r, Y = c, Capacity = Capacity(r, c, rows, cols) });
                }
                grid.Add(line);
            }
            return grid;
        }

        public static List<List<Cell>> CloneGrid(List<List<Cell>> grid)
        {
            var copy = new List<List<Cell>>(grid.Count);
            foreach (var line in grid)
            {
                var newLine = new List<Cell>(line.Count);
                foreach (var cell in line) newLine.Add(cell.Clone());
                copy.Add(newLine);
            }
            return copy;
        }

        public static IEnumerable<Cell> Neighbors(List<List<Cell>> grid, Cell cell)
        {
            if (cell.X > 0) yield return grid[cell.X - 1][cell.Y];
            if (cell.X < grid.Count - 1) yield return grid[cell.X + 1][cell.Y];
            if (cell.Y > 0) yield return grid[cell.X][cell.Y - 1];
            if (cell.Y < grid[0].Count - 1) yield return grid[cell.X][cell.Y + 1];
        }

        /// <summary>Adds one orb and returns the first wave of cells due to explode (empty or one cell).</summary>
        public static List<Cell> PlaceOrb(Cell cell, string owner, string color)
        {
            cell.CurrentCount++;
            cell.Name = owner;
            cell.Color = color;
            return cell.CurrentCount > cell.Capacity ? [cell] : [];
        }

        /// <summary>
        /// Explodes every cell in the wave together, then hands out their orbs.
        /// Returns the next wave.
        /// </summary>
        public static List<Cell> ResolveWave(List<List<Cell>> grid, List<Cell> wave, string owner, string color)
        {
            var targets = new List<Cell>();
            foreach (var cell in wave)
            {
                if (cell.CurrentCount <= cell.Capacity) continue;
                cell.CurrentCount = 0;
                cell.Name = string.Empty;
                cell.Color = string.Empty;
                targets.AddRange(Neighbors(grid, cell));
            }

            var next = new List<Cell>();
            foreach (var target in targets)
            {
                target.CurrentCount++;
                target.Name = owner;
                target.Color = color;
                if (target.CurrentCount > target.Capacity && !next.Contains(target))
                {
                    next.Add(target);
                }
            }
            return next;
        }

        public static bool OnlyOneOwnerLeft(List<List<Cell>> grid)
        {
            string? owner = null;
            foreach (var line in grid)
            {
                foreach (var cell in line)
                {
                    if (cell.CurrentCount == 0) continue;
                    if (owner is not null && owner != cell.Name) return false;
                    owner = cell.Name;
                }
            }
            return true;
        }
    }
}
