namespace BlockChainP34.Models;

public class Transaction
{
    public string Id { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime TimeStamp { get; set; } = DateTime.UtcNow;
    public int LockTime { get; set; }

    public Transaction()
    {
    }

    public Transaction(string from, string to, decimal amount)
        : this(from, to, amount, DateTime.UtcNow, 0)
    {
    }

    public Transaction(string from, string to, decimal amount, DateTime timeStamp)
        : this(from, to, amount, timeStamp, 0)
    {
    }

    public Transaction(string from, string to, decimal amount, DateTime timeStamp, int lockTime)
    {
        Id = Guid.NewGuid().ToString("N");
        From = from;
        To = to;
        Amount = amount;
        TimeStamp = timeStamp;
        LockTime = lockTime;
    }

    public string ToRawString()
    {
        return $"{Id}|{From}|{To}|{Amount}|{TimeStamp:o}|{LockTime}";
    }

    public override string ToString()
    {
        return $"Transaction: {Id}, From: {From}, To: {To}, Amount: {Amount}, Time: {TimeStamp:u}, LockTime: {LockTime}";
    }
}
