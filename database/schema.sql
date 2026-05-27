-- PostgreSQL Schema for fb_api project
-- Thực thi script này trên database

-- =============================================
-- 1. Table: idempotency_keys
-- Lưu key của từng command đã xử lý để tránh duplicate
-- =============================================
CREATE TABLE IF NOT EXISTS public.idempotency_keys
(
    id SERIAL PRIMARY KEY,
    command_id VARCHAR(255) NOT NULL UNIQUE,
    event_id VARCHAR(255) NOT NULL,
    page_id VARCHAR(255) NOT NULL,
    status VARCHAR(50) NOT NULL DEFAULT 'processing', -- processing, succeeded, failed
    result_json TEXT,
    error_message TEXT,
    attempted_at TIMESTAMP WITHOUT TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    completed_at TIMESTAMP WITHOUT TIME ZONE,
    created_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_idempotency_keys_command_id ON public.idempotency_keys(command_id);
CREATE INDEX IF NOT EXISTS idx_idempotency_keys_event_id ON public.idempotency_keys(event_id);
CREATE INDEX IF NOT EXISTS idx_idempotency_keys_status ON public.idempotency_keys(status);

-- =============================================
-- 2. Table: event_records
-- Theo dõi trạng thái xử lý của từng event
-- =============================================
CREATE TABLE IF NOT EXISTS public.event_records
(
    id SERIAL PRIMARY KEY,
    event_id VARCHAR(255) NOT NULL UNIQUE,
    event_type VARCHAR(50) NOT NULL, -- comment, message
    sender_id VARCHAR(255) NOT NULL,
    sender_name VARCHAR(500),
    content TEXT,
    post_id VARCHAR(255),
    comment_id VARCHAR(255),
    page_id VARCHAR(255) NOT NULL,
    status VARCHAR(50) NOT NULL DEFAULT 'received', -- received, processing, completed, failed
    intent VARCHAR(50), -- ask_price, complaint, praise, spam, other
    sentiment VARCHAR(50), -- positive, neutral, negative
    is_spam BOOLEAN DEFAULT FALSE,
    spam_level VARCHAR(50), -- none, mild, severe
    action_taken VARCHAR(100), -- hide, reply, blacklist, review, none
    failure_reason TEXT,
    retry_count INTEGER DEFAULT 0,
    received_at TIMESTAMP WITHOUT TIME ZONE NOT NULL,
    processed_at TIMESTAMP WITHOUT TIME ZONE,
    created_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_event_records_event_id ON public.event_records(event_id);
CREATE INDEX IF NOT EXISTS idx_event_records_page_id ON public.event_records(page_id);
CREATE INDEX IF NOT EXISTS idx_event_records_sender_id ON public.event_records(sender_id);
CREATE INDEX IF NOT EXISTS idx_event_records_status ON public.event_records(status);
CREATE INDEX IF NOT EXISTS idx_event_records_created_at ON public.event_records(created_at DESC);

-- =============================================
-- 3. Table: retry_log
-- Theo dõi lịch sử retry attempts
-- =============================================
CREATE TABLE IF NOT EXISTS public.retry_log
(
    id SERIAL PRIMARY KEY,
    command_id VARCHAR(255) NOT NULL,
    event_id VARCHAR(255) NOT NULL,
    retry_count INTEGER NOT NULL,
    error_code VARCHAR(50),
    error_message TEXT,
    next_retry_at TIMESTAMP WITHOUT TIME ZONE,
    attempted_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_retry_log_command_id ON public.retry_log(command_id);
CREATE INDEX IF NOT EXISTS idx_retry_log_event_id ON public.retry_log(event_id);
CREATE INDEX IF NOT EXISTS idx_retry_log_retry_count ON public.retry_log(retry_count);

-- =============================================
-- 4. Table: dead_letter_messages
-- Lưu message thất bại sau khi hết retry để manual handling
-- =============================================
CREATE TABLE IF NOT EXISTS public.dead_letter_messages
(
    id SERIAL PRIMARY KEY,
    command_id VARCHAR(255) NOT NULL,
    event_id VARCHAR(255) NOT NULL,
    page_id VARCHAR(255) NOT NULL,
    retry_count INTEGER NOT NULL,
    final_error TEXT NOT NULL,
    message_payload TEXT NOT NULL, -- JSON
    acknowledged BOOLEAN DEFAULT FALSE,
    acknowledged_by VARCHAR(255),
    acknowledged_at TIMESTAMP WITHOUT TIME ZONE,
    notes TEXT,
    failed_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_dead_letter_command_id ON public.dead_letter_messages(command_id);
CREATE INDEX IF NOT EXISTS idx_dead_letter_event_id ON public.dead_letter_messages(event_id);
CREATE INDEX IF NOT EXISTS idx_dead_letter_page_id ON public.dead_letter_messages(page_id);
CREATE INDEX IF NOT EXISTS idx_dead_letter_acknowledged ON public.dead_letter_messages(acknowledged);

-- =============================================
-- 5. Table: kafka_offsets (Optional: nếu tracking offset locally)
-- =============================================
CREATE TABLE IF NOT EXISTS public.kafka_offsets
(
    id SERIAL PRIMARY KEY,
    topic VARCHAR(255) NOT NULL,
    partition INTEGER NOT NULL,
    current_offset BIGINT NOT NULL,
    last_committed_at TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT kafka_offsets_unique UNIQUE(topic, partition)
);

CREATE INDEX IF NOT EXISTS idx_kafka_offsets_topic ON public.kafka_offsets(topic);
