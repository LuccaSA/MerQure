using MerQure.RbMQ.Config;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using System;
using System.Net.Security;
using System.Threading.Tasks;

namespace MerQure.RbMQ
{
    /// <summary>
    /// Must be registered as a singleton
    /// </summary>
    public class SharedConnection : IDisposable
    {
        private readonly MerQureConnection _config;
        private readonly object _connectionLock = new object();
        private Task<IConnection> _currentConnection;

        public SharedConnection(IOptions<MerQureConfiguration> options)
        {
            _config = options.Value.Connection;
        }

        /// <summary>
        /// A failed or cancelled connection attempt is not kept: the next call opens a new one, so a broker
        /// unreachable when the first connection is made does not break the instance for its whole lifetime.
        /// </summary>
        public Task<IConnection> CurrentConnection
        {
            get
            {
                lock (_connectionLock)
                {
                    if (_currentConnection is null || _currentConnection.IsFaulted || _currentConnection.IsCanceled)
                    {
                        _currentConnection = GetRabbitMqConnectionAsync(_config);
                    }
                    return _currentConnection;
                }
            }
        }

        private static Task<IConnection> GetRabbitMqConnectionAsync(MerQureConnection rabbitMqConnection)
        {
            ConnectionFactory connectionFactory = new ConnectionFactory
            {
                AutomaticRecoveryEnabled = rabbitMqConnection.AutomaticRecoveryEnabled,
                TopologyRecoveryEnabled = rabbitMqConnection.TopologyRecoveryEnabled,
                ClientProvidedName = rabbitMqConnection.FriendlyName,
                RequestedChannelMax = rabbitMqConnection.RequestedChannelMax
            };

            if (rabbitMqConnection.ConnectionCluster == null && string.IsNullOrEmpty(rabbitMqConnection.ConnectionString))
            {
                throw new ArgumentException("MerQureConnection should provide a ConnectionCluster or ConnectionString");
            }

            if (rabbitMqConnection.ConnectionCluster != null && !string.IsNullOrEmpty(rabbitMqConnection.ConnectionString))
            {
                throw new ArgumentException("MerQureConnection could not provide a ConnectionCluster and ConnectionString at the same time");
            }

            if (rabbitMqConnection.ConnectionCluster is null)
            {
                connectionFactory.Uri = new Uri(rabbitMqConnection.ConnectionString);
                if (connectionFactory.Ssl.Enabled)
                {
                    // RabbitMQ.Client 7.3.0 stopped accepting a certificate name mismatch for amqps:// URIs (GHSA-7xr9-fg47-hh5x):
                    // keep the 7.1.x behaviour, as the cluster configuration below already does.
                    connectionFactory.Ssl.AcceptablePolicyErrors = SslPolicyErrors.RemoteCertificateNameMismatch;
                }
                return connectionFactory.CreateConnectionAsync();
            }
            InitCluster(connectionFactory, rabbitMqConnection.ConnectionCluster);
            return connectionFactory.CreateConnectionAsync(rabbitMqConnection.ConnectionCluster.Nodes);
        }

        private static void InitCluster(ConnectionFactory connectionFactory, MerQureConnectionCluster rabbitMqConnectionCluster)
        {
            connectionFactory.VirtualHost = rabbitMqConnectionCluster.VirtualHost;
            connectionFactory.UserName = rabbitMqConnectionCluster.UserName;
            connectionFactory.Password = rabbitMqConnectionCluster.Password;

            if (rabbitMqConnectionCluster.Ssl)
            {
                connectionFactory.Ssl.Enabled = true;
                connectionFactory.Ssl.Version = connectionFactory.AmqpUriSslProtocols;
                connectionFactory.Ssl.AcceptablePolicyErrors = SslPolicyErrors.RemoteCertificateNameMismatch;
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool dispose)
        {
            _currentConnection?.Dispose();
        }
    }
}