-- LumenTrail · Supabase cloud account/save schema (v2: usernames min 3 chars)
-- Project: jxj2  (https://ejuxwntekhnrybtxhkti.supabase.co)
-- Paste this ENTIRE file into Supabase Dashboard -> SQL Editor -> New query -> Run.
-- It is idempotent. Only creates lt_* objects; it does not touch existing tables.
--
-- Security model:
--   * public.lt_accounts / lt_saves / lt_sessions are RLS-protected and NOT directly accessible by anon.
--   * the browser/publishable key can only call four whitelisted SECURITY DEFINER RPCs.
--   * passwords are sent as a client-derived digest and stored only as a salted SHA-256 hash.
--   * pgcrypto lives in Supabase's "extensions" schema.

begin;

create extension if not exists pgcrypto with schema extensions;

create table if not exists public.lt_accounts (
    username text primary key,
    salt text not null,
    pass_hash text not null,
    created bigint not null default extract(epoch from now())::bigint,
    revision bigint not null default 1 check (revision >= 1)
);

create table if not exists public.lt_saves (
    username text primary key references public.lt_accounts(username) on delete cascade,
    data jsonb not null default '[]'::jsonb,
    updated_at timestamptz not null default now()
);

create table if not exists public.lt_sessions (
    token text primary key,
    username text not null references public.lt_accounts(username) on delete cascade,
    created_at timestamptz not null default now()
);

create index if not exists lt_sessions_username_idx on public.lt_sessions(username);

alter table public.lt_accounts enable row level security;
alter table public.lt_saves enable row level security;
alter table public.lt_sessions enable row level security;

revoke all on table public.lt_accounts from public, anon, authenticated;
revoke all on table public.lt_saves from public, anon, authenticated;
revoke all on table public.lt_sessions from public, anon, authenticated;

-- Return shape matches CloudAccount.cs: {ok,error,code,token,account:{user,created,revision,data}}.
create or replace function public.lt_register(p_user text, p_secret text)
returns jsonb
language plpgsql
security definer
set search_path = public, extensions, pg_temp
as $$
declare
    v_user text := btrim(coalesce(p_user, ''));
    v_salt text;
    v_hash text;
    v_token text;
    v_created bigint;
begin
    if char_length(v_user) < 3 or char_length(v_user) > 16 or position('|' in v_user) > 0 then
        return jsonb_build_object('ok', false, 'error', '用户名需为 3-16 个字符且不能包含 |', 'code', 'invalid_user');
    end if;
    if p_secret is null or char_length(p_secret) < 32 then
        return jsonb_build_object('ok', false, 'error', '密码校验值无效', 'code', 'invalid_pass');
    end if;
    if exists (select 1 from public.lt_accounts where username = v_user) then
        return jsonb_build_object('ok', false, 'error', '该账号已被注册，请直接登录或更换用户名', 'code', 'user_exists');
    end if;

    v_salt := encode(extensions.gen_random_bytes(16), 'hex');
    v_hash := encode(extensions.digest(convert_to(v_salt || '::' || p_secret || '::LumenTrail', 'UTF8'), 'sha256'), 'hex');
    v_token := encode(extensions.gen_random_bytes(32), 'hex');
    v_created := extract(epoch from now())::bigint;

    insert into public.lt_accounts(username, salt, pass_hash, created, revision)
    values (v_user, v_salt, v_hash, v_created, 1);
    insert into public.lt_saves(username, data) values (v_user, '[]'::jsonb);
    insert into public.lt_sessions(token, username) values (v_token, v_user);

    return jsonb_build_object(
        'ok', true, 'error', '', 'code', '', 'token', v_token,
        'account', jsonb_build_object('user', v_user, 'created', v_created, 'revision', 1, 'data', '[]'::jsonb)
    );
end;
$$;

create or replace function public.lt_login(p_user text, p_secret text)
returns jsonb
language plpgsql
security definer
set search_path = public, extensions, pg_temp
as $$
declare
    v_user text := btrim(coalesce(p_user, ''));
    v_rec public.lt_accounts%rowtype;
    v_hash text;
    v_data jsonb;
    v_token text;
begin
    select * into v_rec from public.lt_accounts where username = v_user;
    if not found then
        return jsonb_build_object('ok', false, 'error', '用户名或密码错误', 'code', 'invalid_credentials');
    end if;
    v_hash := encode(extensions.digest(convert_to(v_rec.salt || '::' || coalesce(p_secret, '') || '::LumenTrail', 'UTF8'), 'sha256'), 'hex');
    if v_hash <> v_rec.pass_hash then
        return jsonb_build_object('ok', false, 'error', '用户名或密码错误', 'code', 'invalid_credentials');
    end if;

    select coalesce(s.data, '[]'::jsonb) into v_data from public.lt_saves s where s.username = v_user;
    if v_data is null then v_data := '[]'::jsonb; end if;
    v_token := encode(extensions.gen_random_bytes(32), 'hex');
    insert into public.lt_sessions(token, username) values (v_token, v_user);

    return jsonb_build_object(
        'ok', true, 'error', '', 'code', '', 'token', v_token,
        'account', jsonb_build_object('user', v_rec.username, 'created', v_rec.created, 'revision', v_rec.revision, 'data', v_data)
    );
end;
$$;

-- Optimistic locking: the client must upload with the revision returned by its login/save.
-- A stale baseRevision is rejected (code=conflict) and never overwrites a newer save from another PC.
create or replace function public.lt_sync(p_user text, p_token text, p_base_revision bigint, p_data jsonb)
returns jsonb
language plpgsql
security definer
set search_path = public, extensions, pg_temp
as $$
declare
    v_user text;
    v_rev bigint;
    v_rows integer;
begin
    select s.username into v_user from public.lt_sessions s where s.token = p_token;
    if v_user is null or v_user <> p_user then
        return jsonb_build_object('ok', false, 'error', '登录凭据无效或服务器已重启，请重新登录', 'code', 'unauthorized');
    end if;
    if p_data is null or jsonb_typeof(p_data) <> 'array' then
        return jsonb_build_object('ok', false, 'error', '进度数据必须是数组', 'code', 'invalid_data');
    end if;

    select a.revision into v_rev from public.lt_accounts a where a.username = v_user for update;
    if not found then
        return jsonb_build_object('ok', false, 'error', '账号不存在', 'code', 'not_found');
    end if;
    if p_base_revision is null or p_base_revision <> v_rev then
        return jsonb_build_object('ok', false, 'error', '云端存档已在其他设备更新，请重新登录同步', 'code', 'conflict', 'revision', v_rev);
    end if;

    update public.lt_saves set data = p_data, updated_at = now() where username = v_user;
    get diagnostics v_rows = row_count;
    if v_rows <> 1 then
        return jsonb_build_object('ok', false, 'error', '进度存储记录缺失', 'code', 'not_found');
    end if;
    update public.lt_accounts set revision = v_rev + 1 where username = v_user;
    return jsonb_build_object('ok', true, 'error', '', 'code', '', 'revision', v_rev + 1);
end;
$$;

create or replace function public.lt_logout(p_token text)
returns jsonb
language plpgsql
security definer
set search_path = public, pg_temp
as $$
begin
    delete from public.lt_sessions where token = p_token;
    return jsonb_build_object('ok', true, 'error', '', 'code', '');
end;
$$;

create or replace function public.lt_health()
returns jsonb
language plpgsql
security definer
set search_path = public, pg_temp
as $$
declare
    v_count bigint;
begin
    select count(*) into v_count from public.lt_accounts;
    return jsonb_build_object('ok', true, 'service', 'lumentrail-supabase', 'version', 1, 'accounts', v_count);
end;
$$;

revoke all on function public.lt_register(text, text) from public;
revoke all on function public.lt_login(text, text) from public;
revoke all on function public.lt_sync(text, text, bigint, jsonb) from public;
revoke all on function public.lt_logout(text) from public;
revoke all on function public.lt_health() from public;

grant execute on function public.lt_register(text, text) to anon, authenticated;
grant execute on function public.lt_login(text, text) to anon, authenticated;
grant execute on function public.lt_sync(text, text, bigint, jsonb) to anon, authenticated;
grant execute on function public.lt_logout(text) to anon, authenticated;
grant execute on function public.lt_health() to anon, authenticated;

commit;
