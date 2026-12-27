# 004 — Deployment

## Decision

Use Compose for local operation and Kustomize for Kubernetes. PostgreSQL persists project data. Optional platform services provide OpenTelemetry, Grafana, Prometheus, Loki, Tempo, RabbitMQ, Redis, Valkey and SeaweedFS.

## Consequences

The API can scale across replicas using the shared database. The sample PostgreSQL instance is single-node. Optional services require their own production authentication, backup and capacity planning.
