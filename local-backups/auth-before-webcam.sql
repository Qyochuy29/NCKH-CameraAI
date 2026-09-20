--
-- PostgreSQL database dump
--

\restrict 48bBezSfkBdbWBBRGQfv2wvymUylLR9V43E2jEskPBuWOgenzfS1ybqJfveW5ed

-- Dumped from database version 16.15
-- Dumped by pg_dump version 16.15

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: audit_logs; Type: TABLE; Schema: public; Owner: ai_camera_user
--

CREATE TABLE public.audit_logs (
    id bigint NOT NULL,
    user_id uuid,
    action character varying(50) NOT NULL,
    resource_type character varying(100),
    resource_id uuid,
    old_values jsonb,
    new_values jsonb,
    ip_address inet,
    user_agent text,
    session_id character varying(128),
    "timestamp" timestamp with time zone DEFAULT now() NOT NULL
);


ALTER TABLE public.audit_logs OWNER TO ai_camera_user;

--
-- Name: TABLE audit_logs; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON TABLE public.audit_logs IS 'Immutable audit trail for compliance. Never UPDATE or DELETE rows.';


--
-- Name: COLUMN audit_logs.id; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.id IS 'Sequential BIGINT — efficient for append-only time-range scans.';


--
-- Name: COLUMN audit_logs.user_id; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.user_id IS 'FK → users. NULL if user was deleted (preserves log).';


--
-- Name: COLUMN audit_logs.action; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.action IS 'login | logout | create | update | delete | etc.';


--
-- Name: COLUMN audit_logs.resource_type; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.resource_type IS 'The entity type affected (camera, alert, user, …).';


--
-- Name: COLUMN audit_logs.resource_id; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.resource_id IS 'UUID of the specific entity affected.';


--
-- Name: COLUMN audit_logs.old_values; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.old_values IS 'JSON snapshot of the entity before modification.';


--
-- Name: COLUMN audit_logs.new_values; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.audit_logs.new_values IS 'JSON snapshot of the entity after modification.';


--
-- Name: audit_logs_id_seq; Type: SEQUENCE; Schema: public; Owner: ai_camera_user
--

CREATE SEQUENCE public.audit_logs_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


ALTER SEQUENCE public.audit_logs_id_seq OWNER TO ai_camera_user;

--
-- Name: audit_logs_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: ai_camera_user
--

ALTER SEQUENCE public.audit_logs_id_seq OWNED BY public.audit_logs.id;


--
-- Name: refresh_tokens; Type: TABLE; Schema: public; Owner: ai_camera_user
--

CREATE TABLE public.refresh_tokens (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    user_id uuid NOT NULL,
    token_hash text NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    created_by_ip inet,
    created_at timestamp with time zone DEFAULT now() NOT NULL
);


ALTER TABLE public.refresh_tokens OWNER TO ai_camera_user;

--
-- Name: TABLE refresh_tokens; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON TABLE public.refresh_tokens IS 'JWT refresh token registry. Rotated on every use.';


--
-- Name: audit_logs id; Type: DEFAULT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.audit_logs ALTER COLUMN id SET DEFAULT nextval('public.audit_logs_id_seq'::regclass);


--
-- Data for Name: audit_logs; Type: TABLE DATA; Schema: public; Owner: ai_camera_user
--

COPY public.audit_logs (id, user_id, action, resource_type, resource_id, old_values, new_values, ip_address, user_agent, session_id, "timestamp") FROM stdin;
\.


--
-- Data for Name: refresh_tokens; Type: TABLE DATA; Schema: public; Owner: ai_camera_user
--

COPY public.refresh_tokens (id, user_id, token_hash, expires_at, revoked_at, created_by_ip, created_at) FROM stdin;
\.


--
-- Name: audit_logs_id_seq; Type: SEQUENCE SET; Schema: public; Owner: ai_camera_user
--

SELECT pg_catalog.setval('public.audit_logs_id_seq', 1, false);


--
-- Name: audit_logs audit_logs_pkey; Type: CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.audit_logs
    ADD CONSTRAINT audit_logs_pkey PRIMARY KEY (id);


--
-- Name: refresh_tokens refresh_tokens_pkey; Type: CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.refresh_tokens
    ADD CONSTRAINT refresh_tokens_pkey PRIMARY KEY (id);


--
-- Name: refresh_tokens refresh_tokens_token_hash_key; Type: CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.refresh_tokens
    ADD CONSTRAINT refresh_tokens_token_hash_key UNIQUE (token_hash);


--
-- Name: idx_audit_logs_action; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_audit_logs_action ON public.audit_logs USING btree (action);


--
-- Name: idx_audit_logs_resource; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_audit_logs_resource ON public.audit_logs USING btree (resource_type, resource_id) WHERE (resource_id IS NOT NULL);


--
-- Name: idx_audit_logs_timestamp; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_audit_logs_timestamp ON public.audit_logs USING btree ("timestamp" DESC);


--
-- Name: idx_audit_logs_user_id; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_audit_logs_user_id ON public.audit_logs USING btree (user_id) WHERE (user_id IS NOT NULL);


--
-- Name: idx_refresh_tokens_expires_at; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_refresh_tokens_expires_at ON public.refresh_tokens USING btree (expires_at) WHERE (revoked_at IS NULL);


--
-- Name: idx_refresh_tokens_user_id; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_refresh_tokens_user_id ON public.refresh_tokens USING btree (user_id);


--
-- Name: audit_logs trg_audit_logs_immutable; Type: TRIGGER; Schema: public; Owner: ai_camera_user
--

CREATE TRIGGER trg_audit_logs_immutable BEFORE DELETE OR UPDATE ON public.audit_logs FOR EACH ROW EXECUTE FUNCTION public.fn_protect_audit_logs();


--
-- Name: audit_logs audit_logs_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.audit_logs
    ADD CONSTRAINT audit_logs_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE SET NULL;


--
-- Name: refresh_tokens refresh_tokens_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.refresh_tokens
    ADD CONSTRAINT refresh_tokens_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict 48bBezSfkBdbWBBRGQfv2wvymUylLR9V43E2jEskPBuWOgenzfS1ybqJfveW5ed

