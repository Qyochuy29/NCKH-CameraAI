--
-- PostgreSQL database dump
--

\restrict J7HDVnWzj2DygwhyEwinoovxsOyiRR7jsYpPyLWY7vDGxahgllnB5bSNkm2IGnt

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
-- Name: detections; Type: TABLE; Schema: public; Owner: ai_camera_user
--

CREATE TABLE public.detections (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    camera_id uuid NOT NULL,
    object_type character varying(30) DEFAULT 'Unknown'::character varying NOT NULL,
    confidence numeric(5,4) NOT NULL,
    bounding_box jsonb NOT NULL,
    image_url text,
    "timestamp" timestamp with time zone DEFAULT now() NOT NULL,
    frame_number bigint,
    track_id integer,
    raw_frame_url text,
    metadata jsonb DEFAULT '{}'::jsonb NOT NULL,
    CONSTRAINT chk_detections_bbox CHECK (((bounding_box ? 'x'::text) AND (bounding_box ? 'y'::text) AND (bounding_box ? 'width'::text) AND (bounding_box ? 'height'::text))),
    CONSTRAINT chk_detections_confidence CHECK (((confidence >= (0)::numeric) AND (confidence <= (1)::numeric)))
);


ALTER TABLE public.detections OWNER TO ai_camera_user;

--
-- Name: TABLE detections; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON TABLE public.detections IS 'Individual object detection events from YOLO inference.';


--
-- Name: COLUMN detections.camera_id; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.camera_id IS 'FK → cameras. Cascade delete when camera is removed.';


--
-- Name: COLUMN detections.object_type; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.object_type IS 'Detected class: cell_phone | person | unknown.';


--
-- Name: COLUMN detections.confidence; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.confidence IS 'YOLO confidence score 0.0000–1.0000.';


--
-- Name: COLUMN detections.bounding_box; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.bounding_box IS 'JSONB: {x, y, width, height} in pixels.';


--
-- Name: COLUMN detections.image_url; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.image_url IS 'Object-store URL/path to the cropped detection thumbnail.';


--
-- Name: COLUMN detections."timestamp"; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections."timestamp" IS 'UTC timestamp when the frame was captured.';


--
-- Name: COLUMN detections.track_id; Type: COMMENT; Schema: public; Owner: ai_camera_user
--

COMMENT ON COLUMN public.detections.track_id IS 'ByteTrack persistent ID — links same physical object across frames.';


--
-- Data for Name: detections; Type: TABLE DATA; Schema: public; Owner: ai_camera_user
--

COPY public.detections (id, camera_id, object_type, confidence, bounding_box, image_url, "timestamp", frame_number, track_id, raw_frame_url, metadata) FROM stdin;
\.


--
-- Name: detections detections_pkey; Type: CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.detections
    ADD CONSTRAINT detections_pkey PRIMARY KEY (id);


--
-- Name: idx_detections_bounding_box; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_bounding_box ON public.detections USING gin (bounding_box);


--
-- Name: idx_detections_camera_id; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_camera_id ON public.detections USING btree (camera_id);


--
-- Name: idx_detections_camera_timestamp; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_camera_timestamp ON public.detections USING btree (camera_id, "timestamp" DESC);


--
-- Name: idx_detections_confidence; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_confidence ON public.detections USING btree (confidence DESC);


--
-- Name: idx_detections_object_type; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_object_type ON public.detections USING btree (object_type);


--
-- Name: idx_detections_timestamp; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_timestamp ON public.detections USING btree ("timestamp" DESC);


--
-- Name: idx_detections_track_id; Type: INDEX; Schema: public; Owner: ai_camera_user
--

CREATE INDEX idx_detections_track_id ON public.detections USING btree (track_id) WHERE (track_id IS NOT NULL);


--
-- Name: detections detections_camera_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: ai_camera_user
--

ALTER TABLE ONLY public.detections
    ADD CONSTRAINT detections_camera_id_fkey FOREIGN KEY (camera_id) REFERENCES public.cameras(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict J7HDVnWzj2DygwhyEwinoovxsOyiRR7jsYpPyLWY7vDGxahgllnB5bSNkm2IGnt

