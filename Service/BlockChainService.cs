using System.Text.Json;
using BlockChainP34.Models;

namespace BlockChainP34.Service;

public class BlockChainService
{
    private const decimal InitialMiningReward = 50m;
    private const int BlockTransactionLimit = 10;
    private const int MaxPendingTransactionsPerSender = 3;
    private const int DifficultyAdjustmentInterval = 5;
    private const int TargetBlockTimeSeconds = 10;

    private readonly HashingService _hashing = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public List<Block> Chain { get; } = new();
    public List<Transaction> PendingTransactions { get; private set; } = new();
    public Dictionary<string, decimal> BalancesState { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public int CurrentDifficulty { get; private set; } = 1;
    public bool PersistToDisk { get; set; } = true;
    public bool EnableDifficultyAdjustment { get; set; } = true;
    public TimeSpan TransactionTtl { get; set; } = TimeSpan.FromMinutes(5);

    public string BlockchainFilePath => Path.Combine(AppContext.BaseDirectory, "blockchain.json");
    public string StateSnapshotFilePath => Path.Combine(AppContext.BaseDirectory, "state.json");

    public decimal MiningReward => GetMiningRewardForNextBlock();

    public BlockChainService()
    {
        LoadBlockchain();
        if (!LoadStateSnapshot())
        {
            RebuildState();
        }
    }

    public void ResetToGenesis()
    {
        PendingTransactions.Clear();
        BalancesState.Clear();
        CurrentDifficulty = 1;
        CreateGenesis();

        if (PersistToDisk)
        {
            SaveBlockchain();
            SaveStateSnapshot();
        }
    }

    public decimal GetMiningRewardForNextBlock()
    {
        return GetMiningRewardForBlock(Chain.Count);
    }

    public decimal GetMiningRewardForBlock(int blockIndex)
    {
        var halvings = Math.Max(0, (blockIndex - 1) / 5);
        var reward = InitialMiningReward;

        for (var i = 0; i < halvings; i++)
        {
            reward /= 2m;
        }

        return reward;
    }

    public void AddTransactionToMempool(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var validation = TransactionService.ValidateTransaction(transaction);
        if (!validation.isValid)
            throw new ArgumentException(validation.error, nameof(transaction));

        if (!IsSpecialAddress(transaction.From))
        {
            var pendingFromSender = PendingTransactions.Count(tx =>
                string.Equals(tx.From, transaction.From, StringComparison.OrdinalIgnoreCase));

            if (pendingFromSender >= MaxPendingTransactionsPerSender)
                throw new InvalidOperationException("Spam detected.");

            var availableBalance = GetBalance(transaction.From);
            if (availableBalance < transaction.Amount)
                throw new InvalidOperationException("Insufficient funds.");
        }

        PendingTransactions.Add(transaction);
    }

    public void AddTransaction(Transaction transaction)
    {
        AddTransactionToMempool(transaction);
    }

    public int EvictStaleTransactions(int maxAgeSeconds)
    {
        var now = DateTime.UtcNow;
        var removed = PendingTransactions.RemoveAll(tx => (now - tx.TimeStamp).TotalSeconds > maxAgeSeconds);

        if (removed > 0 && PersistToDisk)
        {
            SaveBlockchain();
        }

        return removed;
    }

    public int EvictStaleTransactions(TimeSpan maxAge)
    {
        return EvictStaleTransactions((int)Math.Max(1, maxAge.TotalSeconds));
    }

    public void MinePendingTransactions(string minerAddress = "Miner")
    {
        EvictStaleTransactions(TransactionTtl);

        var eligibleTransactions = PendingTransactions
            .Where(tx => tx.LockTime <= Chain.Count)
            .OrderByDescending(tx => tx.Amount)
            .ThenBy(tx => tx.TimeStamp)
            .Take(BlockTransactionLimit)
            .ToList();

        if (eligibleTransactions.Count == 0)
            return;

        AddBlock(eligibleTransactions, minerAddress);

        foreach (var tx in eligibleTransactions)
        {
            PendingTransactions.Remove(tx);
        }

        if (PersistToDisk)
        {
            SaveBlockchain();
            SaveStateSnapshot();
        }
    }

    public void AddBlock(List<Transaction> transactions, string minerAddress = "Miner")
    {
        ArgumentNullException.ThrowIfNull(transactions);

        if (Chain.Count == 0)
        {
            CreateGenesis();
        }

        var lastBlock = Chain.Last();
        var reward = GetMiningRewardForNextBlock();

        var blockTransactions = new List<Transaction>
        {
            TransactionService.CreateTransaction("Network", minerAddress, reward)
        };
        blockTransactions.AddRange(transactions);

        var block = new Block(Chain.Count, blockTransactions, lastBlock.Hash, DateTime.UtcNow)
        {
            DifficultyAtMining = CurrentDifficulty
        };
        block.MerkleRoot = _hashing.BuildMerkleRoot(blockTransactions);

        MineBlock(block);
        Chain.Add(block);
        UpdateBalancesState(block);

        if (EnableDifficultyAdjustment)
        {
            AdjustDifficulty();
        }

        if (PersistToDisk)
        {
            SaveBlockchain();
            SaveStateSnapshot();
        }
    }

    public decimal GetBalance(string address)
    {
        decimal balance = 0m;

        foreach (var block in Chain)
        {
            foreach (var tx in block.Transactions)
            {
                if (string.Equals(tx.From, address, StringComparison.OrdinalIgnoreCase))
                    balance -= tx.Amount;

                if (string.Equals(tx.To, address, StringComparison.OrdinalIgnoreCase))
                    balance += tx.Amount;
            }
        }

        foreach (var tx in PendingTransactions)
        {
            if (string.Equals(tx.From, address, StringComparison.OrdinalIgnoreCase))
                balance -= tx.Amount;

            if (string.Equals(tx.To, address, StringComparison.OrdinalIgnoreCase))
                balance += tx.Amount;
        }

        return balance;
    }

    public decimal GetBalanceFast(string address)
    {
        return BalancesState.TryGetValue(address, out var balance) ? balance : 0m;
    }

    public decimal GetBalanceSlow(string address)
    {
        decimal balance = 0m;

        foreach (var block in Chain)
        {
            foreach (var tx in block.Transactions)
            {
                if (string.Equals(tx.From, address, StringComparison.OrdinalIgnoreCase))
                    balance -= tx.Amount;

                if (string.Equals(tx.To, address, StringComparison.OrdinalIgnoreCase))
                    balance += tx.Amount;
            }
        }

        return balance;
    }

    public decimal GetAvailableBalance(string address)
    {
        return GetBalance(address);
    }

    public decimal GetTotalSupply()
    {
        return Chain
            .SelectMany(block => block.Transactions)
            .Where(transaction => string.Equals(transaction.From, "Network", StringComparison.OrdinalIgnoreCase))
            .Sum(transaction => transaction.Amount);
    }

    public bool IsValid()
    {
        for (var i = 0; i < Chain.Count; i++)
        {
            var block = Chain[i];
            var computedHash = _hashing.ComputeHash(block);
            if (!string.Equals(block.Hash, computedHash, StringComparison.OrdinalIgnoreCase))
                return false;

            var expectedPrefix = new string('0', Math.Max(1, block.DifficultyAtMining));
            if (!block.Hash.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
                return false;

            if (i == 0)
            {
                if (block.Index != 0 || block.PrevHash != "0")
                    return false;
            }
            else
            {
                var previous = Chain[i - 1];
                if (!string.Equals(block.PrevHash, previous.Hash, StringComparison.OrdinalIgnoreCase))
                    return false;

                if (block.Index != previous.Index + 1)
                    return false;
            }

            var merkleRoot = _hashing.BuildMerkleRoot(block.Transactions);
            if (!string.Equals(block.MerkleRoot, merkleRoot, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    public void RebuildState()
    {
        BalancesState.Clear();

        foreach (var block in Chain)
        {
            UpdateBalancesState(block);
        }

        if (PersistToDisk)
        {
            SaveStateSnapshot();
        }
    }

    public bool ValidateAndRebuildState()
    {
        BalancesState.Clear();

        foreach (var block in Chain)
        {
            foreach (var tx in block.Transactions)
            {
                ApplyTransactionToState(tx);

                if (!IsSpecialAddress(tx.From) &&
                    BalancesState.TryGetValue(tx.From, out var balance) &&
                    balance < 0m)
                {
                    BalancesState.Clear();
                    return false;
                }
            }
        }

        if (PersistToDisk)
        {
            SaveStateSnapshot();
        }

        return true;
    }

    public void SaveStateSnapshot()
    {
        var json = JsonSerializer.Serialize(BalancesState, _jsonOptions);
        File.WriteAllText(StateSnapshotFilePath, json);
    }

    public bool LoadStateSnapshot()
    {
        if (!File.Exists(StateSnapshotFilePath))
            return false;

        try
        {
            var json = File.ReadAllText(StateSnapshotFilePath);
            var data = JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, _jsonOptions);

            BalancesState = data is null
                ? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, decimal>(data, StringComparer.OrdinalIgnoreCase);

            return true;
        }
        catch
        {
            return false;
        }
    }

    public void SaveBlockchain()
    {
        var json = JsonSerializer.Serialize(Chain, _jsonOptions);
        File.WriteAllText(BlockchainFilePath, json);
    }

    public bool LoadBlockchain()
    {
        if (!File.Exists(BlockchainFilePath))
        {
            CreateGenesis();
            SaveBlockchain();
            return false;
        }

        try
        {
            var json = File.ReadAllText(BlockchainFilePath);
            var data = JsonSerializer.Deserialize<List<Block>>(json, _jsonOptions);

            Chain.Clear();
            if (data is { Count: > 0 })
            {
                Chain.AddRange(data);
            }
            else
            {
                CreateGenesis();
            }

            CurrentDifficulty = Math.Max(1, Chain.Last().DifficultyAtMining);
            return true;
        }
        catch
        {
            CreateGenesis();
            SaveBlockchain();
            return false;
        }
    }

    public int CalculateSimpleNextDifficulty(TimeSpan realElapsedTime)
    {
        if (realElapsedTime.TotalSeconds < TargetBlockTimeSeconds)
            return Math.Max(1, CurrentDifficulty + 1);

        if (realElapsedTime.TotalSeconds > TargetBlockTimeSeconds)
            return Math.Max(1, CurrentDifficulty - 1);

        return Math.Max(1, CurrentDifficulty);
    }

    public int CalculatePreciseNextDifficulty(int sampleCount, TimeSpan realElapsedTime)
    {
        if (sampleCount <= 0)
            return Math.Max(1, CurrentDifficulty);

        var elapsedSeconds = realElapsedTime.TotalSeconds;
        if (elapsedSeconds <= 0)
            elapsedSeconds = 1;

        var newDifficulty = (int)Math.Round(
            CurrentDifficulty * (TargetBlockTimeSeconds * sampleCount) / elapsedSeconds,
            MidpointRounding.AwayFromZero);

        return Math.Max(1, newDifficulty);
    }

    private void CreateGenesis()
    {
        Chain.Clear();

        var block = new Block(0, new List<Transaction>(), "0", DateTime.UtcNow)
        {
            DifficultyAtMining = CurrentDifficulty
        };
        block.MerkleRoot = _hashing.BuildMerkleRoot(block.Transactions);
        MineBlock(block);
        Chain.Add(block);
    }

    private void MineBlock(Block block)
    {
        var targetPrefix = new string('0', Math.Max(1, block.DifficultyAtMining));
        do
        {
            block.Nonce++;
            block.Hash = _hashing.ComputeHash(block);
        }
        while (!block.Hash.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase));
    }

    private void UpdateBalancesState(Block block)
    {
        foreach (var tx in block.Transactions)
        {
            ApplyTransactionToState(tx);
        }
    }

    private void ApplyTransactionToState(Transaction tx)
    {
        if (!IsSpecialAddress(tx.From))
        {
            if (!BalancesState.ContainsKey(tx.From))
                BalancesState[tx.From] = 0m;

            BalancesState[tx.From] -= tx.Amount;
        }

        if (!BalancesState.ContainsKey(tx.To))
            BalancesState[tx.To] = 0m;

        BalancesState[tx.To] += tx.Amount;
    }

    private void AdjustDifficulty()
    {
        if (Chain.Count < 3)
            return;

        var minedBlocks = Chain.Skip(1).ToList();
        var sampleCount = Math.Min(DifficultyAdjustmentInterval, minedBlocks.Count);
        if (sampleCount < 2)
            return;

        var sample = minedBlocks.TakeLast(sampleCount).ToList();
        var realElapsed = sample.Last().Timestamp - sample.First().Timestamp;
        CurrentDifficulty = CalculatePreciseNextDifficulty(sampleCount, realElapsed);
    }

    private static bool IsSpecialAddress(string address)
    {
        return string.Equals(address, "Network", StringComparison.OrdinalIgnoreCase)
            || string.Equals(address, "System", StringComparison.OrdinalIgnoreCase);
    }
}
