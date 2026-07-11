using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using BlockChainP34.Models;
using BlockChainP34.Service;

namespace BlockChainP34.Network;

public class P2PTcpServer
{
    private readonly BlockChainService _blockchainService;
    private readonly P2PClient _client;
    private readonly HashSet<string> _seenTransactions = new(StringComparer.OrdinalIgnoreCase);
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public int Port { get; }

    public P2PTcpServer(int port, BlockChainService blockchainService, P2PClient client)
    {
        Port = port;
        _blockchainService = blockchainService;
        _client = client;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();

        while (!_cts.IsCancellationRequested)
        {
            TcpClient tcpClient;
            try
            {
                tcpClient = await _listener.AcceptTcpClientAsync(_cts.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(tcpClient, _cts.Token));
        }
    }

    public void Stop()
    {
        _cts?.Cancel();
        _listener?.Stop();
    }

    private async Task HandleClientAsync(TcpClient tcpClient, CancellationToken cancellationToken)
    {
        await using var stream = tcpClient.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        var message = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(message))
            return;

        var line = message.Trim();
        if (!line.StartsWith("TX|", StringComparison.OrdinalIgnoreCase))
            return;

        var json = line[3..];
        Transaction? transaction;
        try
        {
            transaction = JsonSerializer.Deserialize<Transaction>(json, _jsonOptions);
        }
        catch
        {
            return;
        }

        if (transaction is null)
            return;

        if (_seenTransactions.Add(transaction.Id))
        {
            try
            {
                _blockchainService.AddTransactionToMempool(transaction);
                Console.WriteLine($"[Server] Received new transaction {transaction.Id}");
                Console.WriteLine("[Gossip] Relaying transaction to peers...");
                await _client.BroadcastTransactionAsync(transaction, cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Server] Transaction rejected: {ex.Message}");
            }
        }
    }
}
