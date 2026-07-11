using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using BlockChainP34.Models;

namespace BlockChainP34.Network;

public class P2PClient
{
    private readonly List<string> _peers = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public string PeersFilePath => Path.Combine(AppContext.BaseDirectory, "peers.json");

    public IReadOnlyList<string> Peers => _peers.AsReadOnly();

    public P2PClient()
    {
        LoadPeers();
    }

    public async Task<bool> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var endpoint = $"{host}:{port}";

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cancellationToken);
            if (!_peers.Any(peer => string.Equals(peer, endpoint, StringComparison.OrdinalIgnoreCase)))
            {
                _peers.Add(endpoint);
                SavePeers();
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> ConnectAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        if (!TryParseEndpoint(endpoint, out var host, out var port))
            return false;

        return await ConnectAsync(host, port, cancellationToken);
    }

    public async Task RestorePeersAsync(CancellationToken cancellationToken = default)
    {
        foreach (var peer in _peers.ToList())
        {
            await ConnectAsync(peer, cancellationToken);
        }
    }

    public async Task BroadcastTransactionAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        foreach (var peer in _peers.ToList())
        {
            await SendTransactionAsync(peer, transaction, cancellationToken);
        }
    }

    public void SavePeers()
    {
        var json = JsonSerializer.Serialize(_peers, _jsonOptions);
        File.WriteAllText(PeersFilePath, json);
    }

    public void LoadPeers()
    {
        if (!File.Exists(PeersFilePath))
            return;

        try
        {
            var json = File.ReadAllText(PeersFilePath);
            var data = JsonSerializer.Deserialize<List<string>>(json, _jsonOptions);
            _peers.Clear();
            if (data is { Count: > 0 })
            {
                foreach (var peer in data)
                {
                    if (!string.IsNullOrWhiteSpace(peer) && !_peers.Contains(peer, StringComparer.OrdinalIgnoreCase))
                        _peers.Add(peer);
                }
            }
        }
        catch
        {
        }
    }

    private async Task SendTransactionAsync(string endpoint, Transaction transaction, CancellationToken cancellationToken)
    {
        if (!TryParseEndpoint(endpoint, out var host, out var port))
            return;

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cancellationToken);

            await using var stream = client.GetStream();
            var payload = JsonSerializer.Serialize(transaction, _jsonOptions);
            var message = $"TX|{payload}\n";
            var bytes = Encoding.UTF8.GetBytes(message);
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        catch
        {
        }
    }

    private static bool TryParseEndpoint(string endpoint, out string host, out int port)
    {
        host = string.Empty;
        port = 0;

        var parts = endpoint.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
            return false;

        host = parts[0];
        return int.TryParse(parts[1], out port);
    }
}
