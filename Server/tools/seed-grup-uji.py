"""Test data for group chat (Pesan → grup). Only for a local test server, never the VPS.

Usage (server running; run seed-pasar-uji.py first, it creates the accounts):
    py Server/tools/seed-grup-uji.py                        # http://localhost:5080
    py Server/tools/seed-grup-uji.py http://localhost:5091
    py Server/tools/seed-grup-uji.py http://localhost:5080 Jems   # also add your own account to the groups

Creates two groups owned by petani_uji with peternak_uji and pembeli_uji, and a short conversation in each.
Running it again deletes petani_uji's earlier test groups first.
"""
import json
import sys
import urllib.error
import urllib.request

BASE = (sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:5080').rstrip('/')
EXTRA = sys.argv[2:]  # extra usernames to put in the groups
PASSWORD = 'UjiPasar2026'  # same throwaway password as seed-pasar-uji.py


def call(method, path, body=None, token=None):
    req = urllib.request.Request(BASE + path, data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header('Content-Type', 'application/json')
    if token:
        req.add_header('Authorization', 'Bearer ' + token)
    try:
        with urllib.request.urlopen(req) as r:
            text = r.read()
            return r.status, json.loads(text) if text else None
    except urllib.error.HTTPError as e:
        text = e.read()
        try:
            return e.code, json.loads(text)
        except ValueError:
            return e.code, {'detail': text[:200].decode(errors='replace')}


def login(name):
    status, r = call('POST', '/api/auth/login', {'login': name, 'password': PASSWORD, 'client': 'web'})
    if status >= 400:
        sys.exit(f'{name}: tidak bisa masuk ({status}). Jalankan seed-pasar-uji.py dulu.')
    return r['accessToken']


def say(token, group, text):
    status, r = call('POST', f'/api/chat/groups/{group}/messages', {'body': text}, token)
    if status >= 400:
        sys.exit(f'Pesan gagal ({status}): {r}')


petani, peternak, pembeli = login('petani_uji'), login('peternak_uji'), login('pembeli_uji')

status, groups = call('GET', '/api/chat/groups', token=petani)
for g in groups or []:
    if g['name'] in ('Petani Kubis Desa', 'Jual Beli Hasil Ternak'):
        call('DELETE', f"/api/chat/groups/{g['id']}", token=petani)


def create(name, icon):
    status, r = call('POST', '/api/chat/groups', {'name': name, 'icon': icon, 'members': ['peternak_uji', 'pembeli_uji', *EXTRA]}, petani)
    if status != 201:
        sys.exit(f'Grup {name} gagal ({status}): {r}')
    return r['id']


kubis = create('Petani Kubis Desa', 'sprout')
say(petani, kubis, 'Halo semua! Grup ini buat diskusi soal tanam kubis ya 🥬')
say(peternak, kubis, 'Siap! Pupuk apa yang paling bagus buat kubis?')
say(pembeli, kubis, 'Aku biasanya pakai kompos, panennya bisa bintang 2.')
say(petani, kubis, 'Besok pagi panen bareng di kebun timur, yuk?')

ternak = create('Jual Beli Hasil Ternak', 'paw')
say(peternak, ternak, 'Ada yang butuh telur? Aku pasang 10 di Pasar Online.')
say(pembeli, ternak, 'Aku ambil 4 ya, sudah kubeli barusan.')

print(f'Selesai: 2 grup dibuat (Petani Kubis Desa, Jual Beli Hasil Ternak) dengan petani_uji, peternak_uji, pembeli_uji'
      + (f' dan {", ".join(EXTRA)}' if EXTRA else '') + f'. Buka {BASE}/#/pesan.')
