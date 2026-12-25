namespace RestAPI.Models.Services
{
    public class CacheVersion
    {
        private long revision;

        public long Id => Interlocked.Read(ref revision);

        public void Reset()
        {
            Interlocked.Increment(ref revision);
        }
    }
}
