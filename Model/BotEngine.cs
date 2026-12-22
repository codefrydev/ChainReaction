using System;
using System.Collections.Generic;
using System.Linq;

namespace ChainReaction.Model
{
    public class BotEngine
    {
        private static readonly Random SharedRng = new();

        /// <summary>
        /// Analyzes the board state and returns the optimal cell to place an orb for the given bot player.
        /// </summary>
        public static Cell? FindBestMove(
            List<List<Cell>> grid,
            int rows,
            int cols,
            Player botPlayer,
            string difficulty,
            Random? rng = null)
        {
            rng ??= SharedRng;
            var validCells = new List<Cell>();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var cell = grid[r][c];
                    if (cell.IsAvailableFor(botPlayer.Name))
                    {
                        validCells.Add(cell);
                    }
                }
            }

            if (validCells.Count == 0) return null;

            var normalizedDifficulty = difficulty?.ToLowerInvariant() switch
            {
                "easy" => "easy",
                "hard" => "hard",
                _ => "medium"
            };

            // Easy mode: 35% chance to make an uncalculated casual move
            if (normalizedDifficulty == "easy" && rng.NextDouble() < 0.35)
            {
                return validCells[rng.Next(validCells.Count)];
            }

            var scoredMoves = new List<(Cell Cell, double Score)>();

            foreach (var cell in validCells)
            {
                double score = EvaluateMove(grid, rows, cols, cell, botPlayer, normalizedDifficulty, rng);
                scoredMoves.Add((cell, score));
            }

            // Order moves by highest score
            var ordered = scoredMoves.OrderByDescending(m => m.Score).ToList();

            if (normalizedDifficulty == "easy")
            {
                // Pick among top 3 moves randomly
                int topK = Math.Min(3, ordered.Count);
                return ordered[rng.Next(topK)].Cell;
            }
            else if (normalizedDifficulty == "medium")
            {
                // If top scores are very close (within 5 points), randomize between them for natural gameplay
                double maxScore = ordered[0].Score;
                var topCandidates = ordered.Where(m => m.Score >= maxScore - 4.0).ToList();
                return topCandidates[rng.Next(topCandidates.Count)].Cell;
            }
            else // Hard / Master
            {
                // Pick highest score (randomize only on exact ties)
                double maxScore = ordered[0].Score;
                var topCandidates = ordered.Where(m => Math.Abs(m.Score - maxScore) < 0.001).ToList();
                return topCandidates[rng.Next(topCandidates.Count)].Cell;
            }
        }

        private static double EvaluateMove(
            List<List<Cell>> grid,
            int rows,
            int cols,
            Cell candidate,
            Player botPlayer,
            string difficulty,
            Random rng)
        {
            double score = 0.0;
            int r = candidate.X;
            int c = candidate.Y;
            int capacity = candidate.Capacity;
            int currentCount = candidate.CurrentCount;
            bool willExplode = (currentCount + 1) > capacity;

            // 1. Positional Value (Corner > Edge > Center in early/mid game)
            if (capacity == 1) // Corner (2 neighbors)
            {
                score += 30.0;
            }
            else if (capacity == 2) // Edge (3 neighbors)
            {
                score += 18.0;
            }
            else // Center (4 neighbors)
            {
                score += 8.0;
            }

            // 2. Danger Zone Analysis (Immediate enemy threat from adjacent cells)
            int adjacentEnemyCriticalCount = 0;
            int adjacentEnemyOrbCount = 0;

            foreach (var nCell in BoardRules.Neighbors(grid, candidate))
            {
                if (!string.IsNullOrEmpty(nCell.Name) && nCell.Name != botPlayer.Name)
                {
                    adjacentEnemyOrbCount += nCell.CurrentCount;
                    if (nCell.IsCritical) // Enemy cell is 1 orb away from exploding!
                    {
                        adjacentEnemyCriticalCount++;
                    }
                }
            }

            if (!willExplode)
            {
                // If we don't explode this turn and put an orb adjacent to an enemy critical cell,
                // the enemy can detonate on their next turn and take our cell!
                if (adjacentEnemyCriticalCount > 0)
                {
                    if (difficulty == "hard")
                        score -= 80.0 * adjacentEnemyCriticalCount;
                    else if (difficulty == "medium")
                        score -= 50.0 * adjacentEnemyCriticalCount;
                    else
                        score -= 20.0 * adjacentEnemyCriticalCount;
                }

                // If this move makes our cell critical and no adjacent enemy is critical,
                // we create an offensive threat against adjacent enemy or empty cells!
                if (currentCount + 1 == capacity)
                {
                    score += 22.0;
                    if (adjacentEnemyOrbCount > 0)
                    {
                        score += 15.0; // Threatening enemy orbs
                    }
                }
                else
                {
                    // Adding orbs to our non-critical cell builds presence
                    score += (currentCount + 1) * 4.0;
                }
            }
            else
            {
                // 3. Explosion & Simulation Analysis
                var simResult = SimulateMove(grid, r, c, botPlayer.Name);

                if (simResult.IsVictory)
                {
                    return 100000.0; // Instant winning move!
                }

                score += simResult.EliminatedPlayers * 300.0;
                score += simResult.EnemyOrbsCaptured * 20.0;
                score += simResult.EnemyCellsCaptured * 25.0;
                score += simResult.NetOrbsGained * 6.0;
                score += simResult.ChainExplosionSteps * 8.0;

                // If our explosion destroyed an adjacent enemy critical cell, bonus for neutralizing threat
                if (adjacentEnemyCriticalCount > 0)
                {
                    score += 60.0 * adjacentEnemyCriticalCount;
                }

                // In Hard difficulty, check post-explosion safety:
                if (difficulty == "hard")
                {
                    int vulnerablePostCells = CountVulnerableCells(simResult.Grid, botPlayer.Name);
                    score -= vulnerablePostCells * 15.0;
                }
            }

            // Add small controlled noise to avoid robotic predictability
            if (difficulty == "easy")
            {
                score += (rng.NextDouble() * 30.0) - 15.0;
            }
            else if (difficulty == "medium")
            {
                score += (rng.NextDouble() * 8.0) - 4.0;
            }
            else // Hard
            {
                score += (rng.NextDouble() * 2.0) - 1.0;
            }

            return score;
        }

        private sealed record SimulationResult(
            List<List<Cell>> Grid,
            int EnemyOrbsCaptured,
            int EnemyCellsCaptured,
            int NetOrbsGained,
            int ChainExplosionSteps,
            int EliminatedPlayers,
            bool IsVictory);

        private static SimulationResult SimulateMove(List<List<Cell>> grid, int row, int col, string botName)
        {
            var board = BoardRules.CloneGrid(grid);
            var before = grid.SelectMany(l => l).Where(c => c.CurrentCount > 0).ToList();
            var ownersBefore = before.Select(c => c.Name).ToHashSet();

            int steps = 0;
            var wave = BoardRules.PlaceOrb(board[row][col], botName, string.Empty);
            while (wave.Count > 0)
            {
                steps++;
                wave = BoardRules.ResolveWave(board, wave, botName, string.Empty);
                if (BoardRules.OnlyOneOwnerLeft(board)) break;
            }

            var after = board.SelectMany(l => l).Where(c => c.CurrentCount > 0).ToList();
            var ownersAfter = after.Select(c => c.Name).ToHashSet();
            var captured = before.Where(c => c.Name != botName && board[c.X][c.Y].Name != c.Name).ToList();

            return new SimulationResult(
                board,
                captured.Sum(c => c.CurrentCount),
                captured.Count,
                after.Where(c => c.Name == botName).Sum(c => c.CurrentCount)
                    - before.Where(c => c.Name == botName).Sum(c => c.CurrentCount),
                steps,
                ownersBefore.Count(n => !ownersAfter.Contains(n)),
                ownersBefore.Count > 1 && ownersAfter.Count == 1 && ownersAfter.Contains(botName));
        }

        private static int CountVulnerableCells(List<List<Cell>> board, string botName) =>
            board.SelectMany(l => l).Count(c =>
                c.Name == botName && c.CurrentCount > 0 &&
                BoardRules.Neighbors(board, c).Any(n => !string.IsNullOrEmpty(n.Name) && n.Name != botName && n.IsCritical));
    }
}
