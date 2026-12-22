namespace ChainReaction.Model
{
    public class WindowSize
    {
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>The space for the board is wider than it is tall.</summary>
        public bool Wide { get; set; }
    }
}
