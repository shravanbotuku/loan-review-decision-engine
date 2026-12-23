# loan-review-decision-engine

> Work in progress. CI builds and pushes an image to ECR from `main`, but nothing has been deployed to a cluster. Nothing here is a measured result.

Scoring rules of the synthetic loan-review application (.NET, ASP.NET Core). Part of a synthetic
lending example on a multi-team EKS platform. Related repos: `eks-platform-infra` (cloud and
cluster) and `eks-platform-gitops` (platform services, policies, tenancy). All data is synthetic.

## What it does

`POST /v1/score` takes an application (amount in cents, term in months, purpose) and returns a
score from 0 to 100 and a recommendation: `approve`, `reject` or `manual-review`, with a reason.
The rules are short and readable in [`src/DecisionEngine/Scoring.cs`](src/DecisionEngine/Scoring.cs).
The service is stateless: no data store, and it calls no other service.

Only the loan-review `api` service calls it, inside the cluster, at
`http://decision-engine.loan-review.svc.cluster.local`. It has no ingress. The contract is in
[`openapi.yaml`](openapi.yaml).

| Endpoint | Purpose |
|---|---|
| `POST /v1/score` | score one application |
| `GET /healthz` | liveness |
| `GET /readyz` | readiness (does not depend on other services) |
| `GET /metrics` | Prometheus text format |

Logs are one JSON object per line on stdout, with a request id (taken from `X-Request-Id` or
generated, and returned in the same header). Request bodies are never logged.

## Run locally

Needs the .NET 10 SDK.

```bash
dotnet test tests/DecisionEngine.Tests
dotnet run --project src/DecisionEngine --urls http://localhost:8080
```

```bash
curl -s -X POST http://localhost:8080/v1/score \
  -H 'Content-Type: application/json' \
  -d '{"applicationId":"demo-1","amount":300000,"termMonths":12,"purpose":"education"}'
```

## Container

```bash
docker build -t decision-engine .
docker run --rm -p 8080:8080 --read-only --user 10001 decision-engine
```

The base images are pinned by digest. The image runs as numeric user 10001, listens on 8080 and
works with a read-only root filesystem.

## Deploy

This repo holds code only. The values for the `charts/app` chart in `eks-platform-gitops` live in the
`loan-review-deploy` repo (folder `decision-engine/`). The image digest there stays empty: it is set by hand
in a reviewed pull request, not by CI.

## Build and release

The workflow is [.github/workflows/ci.yml](.github/workflows/ci.yml); the shared checks are in [scripts/check.sh](scripts/check.sh) (needs Docker with buildx: `bash scripts/check.sh`).

- **Pull request** (job `ci`): the 14 unit tests run with `dotnet test` inside the .NET SDK image the Dockerfile uses (on a copy of the checkout, so no `bin/` or `obj/` is left behind), then the image is built for `linux/amd64` and `linux/arm64` and each is scanned with Trivy; any HIGH or CRITICAL finding that has a fix available fails the job (findings with no fix yet are ignored). Nothing is pushed and the job never logs in to AWS.
- **Main** (job `release`, on push or a manual run): the same checks, then a login to AWS with GitHub OIDC (no stored keys), and a push of one multi-platform image to the ECR repository `loan-review-decision-engine` in us-east-1. If the tag already exists in ECR the job stops without pushing. The job summary shows the digest of the pushed image index.
- **Tag**: `git-<full commit sha>`, one per commit and nothing else (no `latest`). Tags are immutable in ECR.
- **Not done yet**: image signing, an SBOM, and writing the digest into the deploy repository. The workflow has run on `main` and pushed an image to ECR; nothing has been deployed to a cluster.

## Known limits

- Service-to-service authentication relies on network policy only.
- The rules are an illustration, not a credit policy.
- Malformed JSON gets the framework's default 400 body, not the `{"error": ...}` shape.
