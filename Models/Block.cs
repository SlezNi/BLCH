namespace BlockChainP34.Models;

public class Block
{
    public int Index { get; set; }
    public DateTime Timestamp { get; set; }
    public List<Transaction> Transactions { get; set; } = new();
    public string Hash { get; set; } = string.Empty;
    public string PrevHash { get; set; } = string.Empty;
    public int Nonce { get; set; }
    public int DifficultyAtMining { get; set; } = 1;
    public string MerkleRoot { get; set; } = string.Empty;

    public Block()
    {
    }

    public Block(int index, List<Transaction> transactions, string prevHash, DateTime timestamp)
    {
        Index = index;
        Transactions = transactions;
        PrevHash = prevHash;
        Timestamp = timestamp;
        Hash = string.Empty;
        Nonce = 0;
        DifficultyAtMining = 1;
        MerkleRoot = string.Empty;
    }
}
