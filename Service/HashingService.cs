using System.Security.Cryptography;
using System.Text;
using BlockChainP34.Models;

namespace BlockChainP34.Service;

public class HashingService
{
    public string ComputeHash(Block block)
    {
        var data = string.Concat(block.Transactions.Select(t => t.ToRawString()));
        var raw = $"{block.Index}|{block.Timestamp:o}|{data}|{block.PrevHash}|{block.Nonce}|{block.DifficultyAtMining}|{block.MerkleRoot}";
        return Compute(raw);
    }

    public string ComputeTransactionHash(Transaction transaction)
    {
        return Compute(transaction.ToRawString());
    }

    public string BuildMerkleRoot(List<Transaction> transactions)
    {
        if (transactions.Count == 0)
        {
            return Compute(string.Empty);
        }

        var layer = transactions.Select(ComputeTransactionHash).ToList();

        while (layer.Count > 1)
        {
            var nextLayer = new List<string>();

            for (var i = 0; i < layer.Count; i += 2)
            {
                var left = layer[i];
                var right = i + 1 < layer.Count ? layer[i + 1] : left;
                nextLayer.Add(Compute(left + right));
            }

            layer = nextLayer;
        }

        return layer[0];
    }

    public List<string> GetMerkleProof(List<Transaction> transactions, string targetTxId)
    {
        var leafHashes = transactions.Select(ComputeTransactionHash).ToList();
        var index = transactions.FindIndex(tx => string.Equals(tx.Id, targetTxId, StringComparison.Ordinal));
        if (index < 0)
        {
            throw new ArgumentException("Transaction not found in the provided list.", nameof(targetTxId));
        }

        var proof = new List<string>();
        var currentIndex = index;
        var layer = leafHashes;

        while (layer.Count > 1)
        {
            var isRightNode = currentIndex % 2 == 1;
            var siblingIndex = isRightNode ? currentIndex - 1 : currentIndex + 1;
            var siblingHash = siblingIndex < layer.Count ? layer[siblingIndex] : layer[currentIndex];
            proof.Add($"{(isRightNode ? "L" : "R")}:{siblingHash}");

            var nextLayer = new List<string>();
            for (var i = 0; i < layer.Count; i += 2)
            {
                var left = layer[i];
                var right = i + 1 < layer.Count ? layer[i + 1] : left;
                nextLayer.Add(Compute(left + right));
            }

            currentIndex /= 2;
            layer = nextLayer;
        }

        return proof;
    }

    public bool VerifyMerkleProof(string txHash, List<string> proof, string expectedMerkleRoot)
    {
        var currentHash = txHash;

        foreach (var proofItem in proof)
        {
            var separatorIndex = proofItem.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex >= proofItem.Length - 1)
                throw new ArgumentException("Invalid Merkle proof format.", nameof(proof));

            var side = proofItem[..separatorIndex];
            var siblingHash = proofItem[(separatorIndex + 1)..];

            currentHash = side switch
            {
                "L" => Compute(siblingHash + currentHash),
                "R" => Compute(currentHash + siblingHash),
                _ => throw new ArgumentException("Unknown Merkle proof direction.", nameof(proof))
            };
        }

        return string.Equals(currentHash, expectedMerkleRoot, StringComparison.OrdinalIgnoreCase);
    }

    public string ComputeHash(string raw)
    {
        return Compute(raw);
    }

    private static string Compute(string raw)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
