using BlockChainP34.Models;

namespace BlockChainP34.Service;

public class DisplayService
{
    public void PrintChain(List<Block> chain)
    {
        foreach (var block in chain)
        {
            PrintBlock(block);
        }
    }

    public void DisplayBlockchain(List<Block> chain)
    {
        PrintChain(chain);
    }

    public void PrintMempool(List<Transaction> transactions)
    {
        Console.WriteLine("---- Pending Transactions ----");
        if (transactions.Count == 0)
        {
            Console.WriteLine("(empty)");
            return;
        }

        foreach (var tx in transactions)
        {
            Console.WriteLine(tx);
        }
    }

    private static void PrintBlock(Block block)
    {
        Console.WriteLine($"Block {block.Index}");
        Console.WriteLine($"Hash: {block.Hash}");
        Console.WriteLine($"Prev: {block.PrevHash}");
        Console.WriteLine($"Timestamp: {block.Timestamp:u}");
        Console.WriteLine($"Nonce: {block.Nonce}");
        Console.WriteLine($"DifficultyAtMining: {block.DifficultyAtMining}");
        Console.WriteLine($"MerkleRoot: {block.MerkleRoot}");
        foreach (var tx in block.Transactions)
        {
            Console.WriteLine(tx);
        }
        Console.WriteLine("----------------------");
    }
}
