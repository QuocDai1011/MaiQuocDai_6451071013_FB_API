# FB API Project - Restructured Architecture

## 📁 Project Structure

```
fb_api/
├── shared-models/                    # Shared message models & entities
│   ├── Messages/
│   │   ├── RawEvent.cs              # Webhook → Core Service
│   │   ├── ReplyCommand.cs          # Core Service → Backend API
│   │   ├── SendRetry.cs             # Retry Service → Backend API
│   │   ├── SendFailed.cs            # Backend API → Retry Service
│   │   ├── DeadLetter.cs            # Final failed messages
│   │   └── FacebookPayload.cs       # Facebook webhook payload
│   ├── Entities/
│   │   └── DatabaseEntities.cs      # EF Core entities for PostgreSQL
│   └── shared-models.csproj
│
├── infrastructure/                   # Shared configuration
│   ├── appsettings.json             # Common config
│   ├── appsettings.Development.json # Development overrides
│   └── schema.sql                   # PostgreSQL schema
│
├── services/
│   ├── webhook-service/             # Port 3001
│   │   ├── src/
│   │   │   ├── Controllers/
│   │   │   │   └── WebhookController.cs
│   │   │   ├── Services/
│   │   │   │   ├── SignatureVerifier.cs
│   │   │   │   ├── EventNormalizer.cs
│   │   │   │   └── KafkaProducerService.cs
│   │   │   └── Models/
│   │   ├── Program.cs
│   │   └── webhook-service.csproj
│   │
│   ├── core-service/                # Port 3002
│   │   ├── src/
│   │   │   ├── Controllers/
│   │   │   ├── Services/
│   │   │   │   ├── SpamDetector.cs
│   │   │   │   ├── GroqAnalyzer.cs (AI Analysis)
│   │   │   │   └── KafkaReplyCommandPublisher.cs
│   │   │   ├── Models/
│   │   │   │   └── AiAnalysisResult.cs
│   │   │   └── Workers/
│   │   │       └── EventProcessorWorker.cs
│   │   ├── Program.cs
│   │   └── core-service.csproj
│   │
│   ├── backend-api/                 # Port 3000 (TODO)
│   ├── retry-service/               # Port 3003 (TODO)
│   └── dashboard-api/               # TODO
│
└── database/
    └── schema.sql                   # PostgreSQL migrations
```

## 🔄 Message Flow

### 1. Webhook → Raw Event

```
Facebook → webhook-service (3001)
  1. Verify HMAC-SHA256 signature
  2. Parse & normalize payload
  3. Publish RawEvent to Kafka: raw_events
```

### 2. Raw Event → Reply Command

```
Kafka: raw_events → core-service (3002)
  1. Consume RawEvent
  2. Spam detection (heuristic)
  3. AI analysis (intent + sentiment via Groq)
  4. Decide action (reply, hide, none)
  5. Publish ReplyCommand to Kafka: reply_commands
```

### 3. Reply Command → Send/Retry

```
Kafka: reply_commands → backend-api (3000)
  1. Consume ReplyCommand
  2. Check idempotency key in DB
  3. Call Facebook Graph API
  4. Save idempotency key if success
  5. Publish SendFailed if error → Kafka: send_failed
```

### 4. Retry Logic

```
Kafka: send_failed → retry-service (3003)
  1. Consume SendFailed
  2. Calculate exponential backoff
  3. If retries < MAX: publish SendRetry → Kafka: send_retry
  4. If retries >= MAX: publish DeadLetter → Kafka: dead_letter
```

### 5. Dead Letter Queue

```
Kafka: dead_letter
  - No consumer service (monitoring only)
  - Prometheus tracks offset to alert on new messages
  - Alertmanager sends to Slack/Email
  - Admin uses Kafdrop to view & manual recovery
```

## 🔧 Configuration

All services load shared config from `infrastructure/`:

- Base config: `appsettings.json`
- Environment-specific: `appsettings.{Environment}.json`
- Services can override via env vars or local `appsettings.json`

### Key Settings

```json
{
  "Kafka": {
    "BootstrapServers": "kafka:29092",
    "RawEventsTopic": "raw_events",
    "ReplyCommandsTopic": "reply_commands",
    "SendFailedTopic": "send_failed",
    "SendRetryTopic": "send_retry",
    "DeadLetterTopic": "dead_letter"
  },
  "Database": {
    "ConnectionString": "Host=db;Port=5432;Database=fb_api;Username=postgres;Password=postgres;"
  },
  "Facebook": {
    "VerifyToken": "...",
    "AccessToken": "...",
    "AppSecret": "..."
  },
  "AiService": {
    "Provider": "Groq",
    "ApiKey": "...",
    "Model": "mixtral-8x7b-32768"
  },
  "Retry": {
    "MaxAttempts": 3,
    "InitialDelaySeconds": 1,
    "BackoffMultiplier": 2.0
  }
}
```

## 📋 Database Schema

PostgreSQL tables created via `database/schema.sql`:

1. **idempotency_keys** - Prevent duplicate command execution
2. **event_records** - Track event processing status
3. **retry_log** - History of retry attempts
4. **dead_letter_messages** - Failed messages for manual review
5. **kafka_offsets** - Optional local offset tracking

## ✅ Completed

- ✅ Shared models (messages & entities)
- ✅ PostgreSQL schema
- ✅ Shared configuration
- ✅ Webhook service restructured (src/ folder)
- ✅ Core service restructured (src/ folder, worker pattern)

## 🚀 TODO

- [ ] Backend API (consume reply_commands, call Facebook API)
- [ ] Retry Service (consume send_failed, implement backoff)
- [ ] Dashboard API (REST endpoints, monitoring)
- [ ] Docker Compose setup
- [ ] Prometheus + Alertmanager integration
- [ ] Kafdrop for Kafka UI
- [ ] Integration tests
- [ ] CI/CD pipeline

## 🧪 Running Services Locally

```bash
# Create PostgreSQL database
psql -U postgres -d fb_api < database/schema.sql

# Start Kafka (docker-compose or local)
kafka-broker-start.sh config/server.properties

# Run services
cd services/webhook-service && dotnet run
cd services/core-service && dotnet run
# etc.
```

## 📚 References

- [Confluent Kafka .NET](https://github.com/confluentinc/confluent-kafka-dotnet)
- [Groq API Docs](https://console.groq.com/docs)
- [Facebook Graph API](https://developers.facebook.com/docs/graph-api)
