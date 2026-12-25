namespace RestAPI.Models
{
    public class RuleException : Exception
    {
        public int Status { get; }

        public RuleException(string message, int status = 400) : base(message)
        {
            Status = status;
        }
    }
}
