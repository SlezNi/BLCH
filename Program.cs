using System.Diagnostics;
using System.Globalization;
using BlockChainP34.Models;
using BlockChainP34.Service;

var displayService = new DisplayService();
var blockchainService = new BlockChainService();
var hashingService = new HashingService();

var temporaryTransactions = new List<Transaction>();

while (true)
{
    Console.WriteLine();
    Console.WriteLine("========= BLOCKCHAIN MENU =========");
    Console.WriteLine("1. Add transaction");
    Console.WriteLine("2. Mine block");
    Console.WriteLine("3. Show blockchain");
    Console.WriteLine("4. Validate blockchain");
    Console.WriteLine("5. Show mempool");
    Console.WriteLine("6. Rebuild / load state");
    Console.WriteLine("7. Benchmark balances");
    Console.WriteLine("8. SPV proof demo");
    Console.WriteLine("9. Save state snapshot");
    Console.WriteLine("0. Exit");
    Console.Write("Select: ");

    var choice = Console.ReadLine();
    Console.WriteLine();

    switch (choice)
    {
        case "1":
            AddTransactionMenu(temporaryTransactions);
            break;

        case "2":
            MineMenu(blockchainService, temporaryTransactions);
            break;

        case "3":
            displayService.PrintChain(blockchainService.Chain);
            break;

        case "4":
            Console.WriteLine(blockchainService.IsValid()
                ? "Blockchain is valid."
                : "Blockchain is invalid.");
            break;

        case "5":
            displayService.PrintMempool(blockchainService.PendingTransactions);
            break;

        case "6":
            if (!blockchainService.LoadBlockchain())
            {
                Console.WriteLine("Blockchain file was not found. Genesis block created.");
            }

            if (!blockchainService.LoadStateSnapshot())
            {
                blockchainService.RebuildState();
                Console.WriteLine("State rebuilt from chain.");
            }
            else
            {
                Console.WriteLine("State loaded from snapshot.");
            }
            break;

        case "7":
            RunBenchmark(blockchainService);
            break;

        case "8":
            RunSpvDemo(blockchainService, hashingService);
            break;

        case "9":
            blockchainService.SaveStateSnapshot();
            blockchainService.SaveBlockchain();
            Console.WriteLine("Saved.");
            break;

        case "0":
            blockchainService.SaveStateSnapshot();
            blockchainService.SaveBlockchain();
            return;

        default:
            Console.WriteLine("Unknown option.");
            break;
    }
}

static void AddTransactionMenu(List<Transaction> temporaryTransactions)
{
    Console.Write("Sender: ");
    var from = Console.ReadLine() ?? string.Empty;

    Console.Write("Receiver: ");
    var to = Console.ReadLine() ?? string.Empty;

    Console.Write("Amount: ");
    if (!TryReadDecimal(out var amount))
    {
        Console.WriteLine("Invalid amount.");
        return;
    }

    Console.Write("LockTime (optional, default 0): ");
    var lockText = Console.ReadLine();
    if (!int.TryParse(lockText, out var lockTime))
        lockTime = 0;

    var tx = TransactionService.CreateTransaction(from, to, amount, DateTime.UtcNow, lockTime);
    temporaryTransactions.Add(tx);

    Console.WriteLine("Transaction added to temporary list.");
}

static void MineMenu(BlockChainService blockchainService, List<Transaction> temporaryTransactions)
{
    foreach (var tx in temporaryTransactions.ToList())
    {
        try
        {
            blockchainService.AddTransactionToMempool(tx);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Skipping transaction {tx.Id}: {ex.Message}");
        }
    }

    blockchainService.MinePendingTransactions();
    temporaryTransactions.Clear();

    Console.WriteLine("Mining completed.");
    Console.WriteLine($"Current difficulty: {blockchainService.CurrentDifficulty}");
}

static void RunBenchmark(BlockChainService blockchainService)
{
    const int blocksToGenerate = 10_000;

    var tempService = new BlockChainService();
    tempService.EnableDifficultyAdjustment = false;
    tempService.PersistToDisk = false;
    tempService.ResetToGenesis();

    var createWatch = Stopwatch.StartNew();
    for (var i = 0; i < blocksToGenerate; i++)
    {
        tempService.AddBlock(new List<Transaction>
        {
            TransactionService.CreateTransaction("Alice", "Bob", (i % 100) + 1)
        });
    }
    createWatch.Stop();

    tempService.RebuildState();

    var oldWatch = Stopwatch.StartNew();
    var oldBalance = tempService.GetBalanceSlow("Bob");
    oldWatch.Stop();

    var fastWatch = Stopwatch.StartNew();
    var fastBalance = tempService.GetBalanceFast("Bob");
    fastWatch.Stop();

    Console.WriteLine($"Generated blocks: {blocksToGenerate} in {createWatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"Old method balance: {oldBalance}, time: {oldWatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"Fast method balance: {fastBalance}, time: {fastWatch.ElapsedMilliseconds} ms");
}

static void RunSpvDemo(BlockChainService blockchainService, HashingService hashingService)
{
    var block = blockchainService.Chain.LastOrDefault(b => b.Transactions.Count > 1);
    if (block is null)
    {
        Console.WriteLine("No suitable block found. Mine a block with at least two transactions first.");
        return;
    }

    var tx = block.Transactions.FirstOrDefault(t => !string.Equals(t.From, "Network", StringComparison.OrdinalIgnoreCase));
    if (tx is null)
    {
        Console.WriteLine("No suitable transaction found in the block.");
        return;
    }

    var proof = hashingService.GetMerkleProof(block.Transactions, tx.Id);
    var txHash = hashingService.ComputeTransactionHash(tx);
    var verified = hashingService.VerifyMerkleProof(txHash, proof, block.MerkleRoot);

    Console.WriteLine($"Target transaction ID: {tx.Id}");
    Console.WriteLine($"Transaction hash: {txHash}");
    Console.WriteLine("Merkle proof path:");
    foreach (var item in proof)
    {
        Console.WriteLine($"  {item}");
    }
    Console.WriteLine($"Expected merkle root: {block.MerkleRoot}");
    Console.WriteLine(verified ? "[SPV Verification Passed: TRUE]" : "[SPV Verification Passed: FALSE]");
}

static bool TryReadDecimal(out decimal value)
{
    var text = Console.ReadLine() ?? string.Empty;
    return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
        || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
