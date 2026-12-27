# Infrastructure components

The local stack uses PostgreSQL for durable documents. Optional components are OpenTelemetry Collector for transport, Prometheus for metrics, Loki for logs, Tempo for traces and Grafana for exploration. RabbitMQ provides messaging, Redis 8 provides a cache under its AGPLv3 option, and Valkey is an optional BSD-licensed alternative and SeaweedFS provides S3-compatible object storage.

The Compose overlay provides development instances. Select and pin production image digests, configure access control, and evaluate licenses and operational requirements for the versions deployed. Cloudflare Tunnel is an optional external access service. The Kubernetes base currently includes the API, web and PostgreSQL. Additional platform charts and production hardening remain deployment work.

Redis 8 offers AGPLv3 as an open-source licensing option. Review the [Redis license terms](https://redis.io/legal/licenses/) for the deployed version. Valkey is available with the `valkey` Compose profile as an alternative.
