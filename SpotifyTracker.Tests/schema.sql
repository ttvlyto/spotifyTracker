--
-- PostgreSQL database dump
--

\restrict fva8FcXWfQYXANblSzGqfr7L4UKgfCWKNzDw7GRBeVf0wJchm0Z4evyhlXoivPm

-- Dumped from database version 17.11 (Debian 17.11-1.pgdg13+2)
-- Dumped by pg_dump version 17.11 (Debian 17.11-1.pgdg13+2)

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: set_updated_at(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.set_updated_at() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    NEW.updated_at = now();
    RETURN NEW;
END;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: albums; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.albums (
    id text NOT NULL,
    name text NOT NULL,
    album_type text,
    release_date text,
    release_date_precision text,
    total_tracks integer,
    image_url text,
    fetched_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: artists; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.artists (
    id text NOT NULL,
    name text NOT NULL,
    genres text[] DEFAULT '{}'::text[] NOT NULL,
    image_url text,
    fetched_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: plays; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.plays (
    user_id uuid NOT NULL,
    played_at timestamp with time zone NOT NULL,
    track_id text NOT NULL,
    context_type text,
    context_uri text,
    raw jsonb,
    inserted_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: track_artists; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.track_artists (
    track_id text NOT NULL,
    artist_id text NOT NULL,
    "position" smallint DEFAULT 0 NOT NULL
);


--
-- Name: tracks; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.tracks (
    id text NOT NULL,
    name text NOT NULL,
    album_id text,
    duration_ms integer NOT NULL,
    explicit boolean,
    isrc text,
    fetched_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: play_detail; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.play_detail AS
 SELECT p.user_id,
    p.played_at,
    p.context_type,
    p.context_uri,
    t.id AS track_id,
    t.name AS track,
    t.duration_ms,
    t.isrc,
    a.id AS artist_id,
    a.name AS artist,
    a.genres,
    al.name AS album,
    al.release_date
   FROM ((((public.plays p
     JOIN public.tracks t ON ((t.id = p.track_id)))
     LEFT JOIN public.albums al ON ((al.id = t.album_id)))
     LEFT JOIN public.track_artists ta ON (((ta.track_id = t.id) AND (ta."position" = 0))))
     LEFT JOIN public.artists a ON ((a.id = ta.artist_id)));


--
-- Name: users; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.users (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    spotify_id text NOT NULL,
    display_name text,
    email text,
    country text,
    refresh_token text,
    scopes text[],
    last_polled_at timestamp with time zone,
    last_played_at timestamp with time zone,
    poll_enabled boolean DEFAULT true NOT NULL,
    poll_failures integer DEFAULT 0 NOT NULL,
    timezone text DEFAULT 'America/Los_Angeles'::text NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    last_error text
);


--
-- Name: albums albums_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.albums
    ADD CONSTRAINT albums_pkey PRIMARY KEY (id);


--
-- Name: artists artists_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.artists
    ADD CONSTRAINT artists_pkey PRIMARY KEY (id);


--
-- Name: plays plays_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.plays
    ADD CONSTRAINT plays_pkey PRIMARY KEY (user_id, played_at);


--
-- Name: track_artists track_artists_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.track_artists
    ADD CONSTRAINT track_artists_pkey PRIMARY KEY (track_id, artist_id);


--
-- Name: tracks tracks_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.tracks
    ADD CONSTRAINT tracks_pkey PRIMARY KEY (id);


--
-- Name: users users_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);


--
-- Name: users users_spotify_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_spotify_id_key UNIQUE (spotify_id);


--
-- Name: artists_fetched_at_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX artists_fetched_at_idx ON public.artists USING btree (fetched_at);


--
-- Name: artists_genres_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX artists_genres_idx ON public.artists USING gin (genres);


--
-- Name: plays_context_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX plays_context_idx ON public.plays USING btree (user_id, context_uri) WHERE (context_uri IS NOT NULL);


--
-- Name: plays_played_at_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX plays_played_at_idx ON public.plays USING btree (played_at);


--
-- Name: plays_user_track_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX plays_user_track_idx ON public.plays USING btree (user_id, track_id);


--
-- Name: track_artists_artist_id_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX track_artists_artist_id_idx ON public.track_artists USING btree (artist_id);


--
-- Name: tracks_album_id_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX tracks_album_id_idx ON public.tracks USING btree (album_id);


--
-- Name: users_due_for_poll_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX users_due_for_poll_idx ON public.users USING btree (last_polled_at NULLS FIRST) WHERE poll_enabled;


--
-- Name: users users_set_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER users_set_updated_at BEFORE UPDATE ON public.users FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: plays plays_track_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.plays
    ADD CONSTRAINT plays_track_id_fkey FOREIGN KEY (track_id) REFERENCES public.tracks(id);


--
-- Name: plays plays_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.plays
    ADD CONSTRAINT plays_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: track_artists track_artists_artist_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.track_artists
    ADD CONSTRAINT track_artists_artist_id_fkey FOREIGN KEY (artist_id) REFERENCES public.artists(id) ON DELETE CASCADE;


--
-- Name: track_artists track_artists_track_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.track_artists
    ADD CONSTRAINT track_artists_track_id_fkey FOREIGN KEY (track_id) REFERENCES public.tracks(id) ON DELETE CASCADE;


--
-- Name: tracks tracks_album_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.tracks
    ADD CONSTRAINT tracks_album_id_fkey FOREIGN KEY (album_id) REFERENCES public.albums(id) ON DELETE SET NULL;


--
-- PostgreSQL database dump complete
--

\unrestrict fva8FcXWfQYXANblSzGqfr7L4UKgfCWKNzDw7GRBeVf0wJchm0Z4evyhlXoivPm

