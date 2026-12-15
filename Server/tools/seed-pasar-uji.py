"""Test data for the Pasar Online: players with a full bag, so selling from the portal can be tried.

Only for a local test server, never the VPS. Usage (server running):
    py Server/tools/seed-pasar-uji.py                       # http://localhost:5080
    py Server/tools/seed-pasar-uji.py http://localhost:5091

Creates (or reuses) three accounts, all with the test password below:
  - petani_uji  : bag with vegetables, fruit, a mutation, eggs, milk, fish, wood and seeds in several star qualities,
                  plus one tool (cannot be sold, to show that case). Has a sales history made by pembeli_uji:
                  watermelon sold out, cabbage partly sold (still on sale), spinach partly sold then cancelled
                  (rest back in the mailbox), wood cancelled unsold.
  - peternak_uji: animal products; has eggs on the market (so "termurah di pasar" shows a price), some already bought.
  - pembeli_uji : no items, only gold, to try buying; its bought items wait in its Kotak Surat.
Running it again cancels the accounts' active listings and re-uploads the bags (a fresh farm save each time).
"""
import json
import sys
import urllib.error
import urllib.request

BASE = (sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:5080').rstrip('/')
PASSWORD = 'UjiPasar2026'  # throwaway password for local test accounts only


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


def account(name):
    status, r = call('POST', '/api/auth/register', {'username': name, 'email': f'{name}@contoh.test', 'password': PASSWORD, 'client': 'web'})
    if status >= 400:
        status, r = call('POST', '/api/auth/login', {'login': name, 'password': PASSWORD, 'client': 'web'})
    if status >= 400:
        sys.exit(f'{name}: tidak bisa daftar/masuk ({status}) {r}')
    return r['accessToken']


def farm(day, slots):
    return {
        'gold': 0, 'day': day, 'hasSlotInventory': True, 'inventoryLayoutVersion': 1, 'backpackLevel': 2,
        'villageProgress': {'level': 2}, 'playerHouse': {'currentLevel': 1},
        'inventorySlots': [{'slotIndex': i, 'itemId': item, 'count': count, 'qualityStars': stars}
                           for i, (item, count, stars) in enumerate(slots)],
    }


def upload(token, save):
    status, current = call('GET', '/api/saves/1', token=token)
    version = current['version'] if status == 200 and current else 0
    status, r = call('PUT', '/api/saves/1', {'expectedVersion': version, 'data': json.dumps(save)}, token)
    if status >= 400:
        sys.exit(f'Save gagal ({status}): {r}')


def cancel_active(token):
    status, mine = call('GET', '/api/market/listings/mine', token=token)
    for l in (mine or []) if status == 200 else []:
        if l['status'] == 'Active':
            call('POST', f"/api/market/listings/{l['id']}/cancel", {}, token)


def sell(token, item, quality, qty, price=None):
    if price is None:
        status, d = call('GET', '/api/market/sellable', token=token)
        it = next(i for i in d['items'] if i['itemId'] == item and i['quality'] == quality)
        price = it['suggestedPrice']
    status, r = call('POST', '/api/market/listings', {'itemId': item, 'quality': quality, 'quantity': qty, 'unitPrice': price}, token)
    if status != 201:
        sys.exit(f'Jual {item} gagal ({status}): {r}')
    return r['listing']['id']


def buy(token, listing, qty):
    status, r = call('POST', f'/api/market/listings/{listing}/buy', {'quantity': qty}, token)
    if status >= 400:
        sys.exit(f'Beli gagal ({status}): {r}')


pembeli = account('pembeli_uji')
petani = account('petani_uji')
peternak = account('peternak_uji')
for t in (petani, peternak):
    cancel_active(t)

upload(petani, farm(24, [
    ('item.cabbage', 18, 0), ('item.cabbage', 6, 2), ('item.spinach', 12, 0), ('item.watermelon', 4, 1),
    ('item.apple_fruit', 9, 0), ('item.apple_fruit', 3, 3), ('item.apple_fruit_mutation', 1, 0),
    ('item.egg', 10, 0), ('item.milk', 5, 1), ('item.lake_bass', 2, 0), ('item.koi', 1, 0),
    ('item.wood', 40, 0), ('item.broccoli_seed', 15, 0), ('item.hoe_tool', 1, 0),
]))

upload(peternak, farm(41, [('item.egg', 30, 0), ('item.duck_egg', 8, 0), ('item.goat_milk', 6, 2)]))
status, sellable = call('GET', '/api/market/sellable', token=peternak)
egg = next((i for i in sellable.get('items', []) if i['itemId'] == 'item.egg' and i['quality'] == 0), None) if status == 200 else None
if egg:
    status, r = call('POST', '/api/market/listings', {'itemId': 'item.egg', 'quality': 0, 'quantity': 10, 'unitPrice': egg['suggestedPrice']}, peternak)
    print('peternak_uji pasang 10 telur:', 'ok' if status == 201 else r.get('detail'))
    if status == 201:
        buy(pembeli, r['listing']['id'], 4)

# Sales history for petani_uji, bought by pembeli_uji.
buy(pembeli, sell(petani, 'item.watermelon', 1, 4), 4)              # sold out
buy(pembeli, sell(petani, 'item.cabbage', 0, 10), 3)                # partly sold, still on sale
spinach = sell(petani, 'item.spinach', 0, 12)
buy(pembeli, spinach, 5)
call('POST', f'/api/market/listings/{spinach}/cancel', {}, petani)  # rest goes back to the mailbox
call('POST', f"/api/market/listings/{sell(petani, 'item.wood', 0, 20)}/cancel", {}, petani)  # nothing sold
sell(petani, 'item.apple_fruit', 0, 5)                              # on sale, nobody bought yet
print('Riwayat jual-beli petani_uji dibuat (semangka habis, kubis sebagian, bayam dibatalkan, kayu dibatalkan, apel tayang).')
print(f'Selesai. Masuk di {BASE}/#/masuk sebagai petani_uji, peternak_uji atau pembeli_uji (kata sandi uji ada di skrip ini), '
      'lalu buka Market Store → "+ Jual barangku".')
