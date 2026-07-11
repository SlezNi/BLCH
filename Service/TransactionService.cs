using BlockChainP34.Models;

namespace BlockChainP34.Service;

public record TransactionValidationResult(bool isValid, string error);

public static class TransactionService
{
    public static Transaction CreateTransaction(string from, string to, decimal amount)
    {
        return new Transaction(from, to, amount);
    }

    public static Transaction CreateTransaction(string from, string to, decimal amount, DateTime timeStamp)
    {
        return new Transaction(from, to, amount, timeStamp);
    }

    public static Transaction CreateTransaction(string from, string to, decimal amount, DateTime timeStamp, int lockTime)
    {
        return new Transaction(from, to, amount, timeStamp, lockTime);
    }

    public static Transaction CreateTransaction(string from, string to, decimal amount, int lockTime)
    {
        return new Transaction(from, to, amount, DateTime.UtcNow, lockTime);
    }

    public static TransactionValidationResult ValidateTransaction(Transaction transaction)
    {
        if (transaction is null)
            return new TransactionValidationResult(false, "Transaction cannot be null");

        if (string.IsNullOrWhiteSpace(transaction.From))
            return new TransactionValidationResult(false, "Sender address is required");

        if (string.IsNullOrWhiteSpace(transaction.To))
            return new TransactionValidationResult(false, "Receiver address is required");

        if (transaction.Amount <= 0)
            return new TransactionValidationResult(false, "Transaction amount must be greater than zero");

        if (transaction.LockTime < 0)
            return new TransactionValidationResult(false, "LockTime cannot be negative");

        return new TransactionValidationResult(true, string.Empty);
    }
}
