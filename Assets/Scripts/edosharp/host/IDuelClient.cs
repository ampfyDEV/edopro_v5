namespace Edosharp.Host
{
    public interface IDuelClient
    {
        void OnMessage(byte[] msg);
    }
}