// Sorts catalog items into groups people recognise (vegetables, fruit, plants, animals, …).
// The data sheet's own categories are too broad: "Food" holds vegetables, fruit and dishes alike.

export const GROUPS = [
  { key: 'sayuran', label: 'Sayuran', icon: 'leaf', hint: 'Hasil panen sayur dari ladang.' },
  { key: 'buah', label: 'Buah', icon: 'apple', hint: 'Buah dari pohon, semak, dan ladang.' },
  { key: 'tumbuhan', label: 'Tumbuhan', icon: 'flower', hint: 'Bunga, padi-padian, dan tanaman liar.' },
  { key: 'hewan', label: 'Hewan', icon: 'paw', hint: 'Hasil ternak, pakan, obat, dan kotoran hewan.' },
  { key: 'ikan', label: 'Ikan & Umpan', icon: 'fish', hint: 'Tangkapan, umpan, pakan ikan, dan sampah pancingan.' },
  { key: 'masakan', label: 'Masakan', icon: 'bowl', hint: 'Makanan olahan dari dapur dan cafe.' },
  { key: 'benih', label: 'Benih & Bibit', icon: 'sprout', hint: 'Benih tanaman ladang dan bibit pohon.' },
  { key: 'pupuk', label: 'Pupuk & Tanah', icon: 'flask', hint: 'Pupuk, penguat panen, dan mineral tanah.' },
  { key: 'alat', label: 'Alat', icon: 'wrench', hint: 'Peralatan dan penyiram.' },
  { key: 'bahan', label: 'Bahan Lain', icon: 'folder', hint: 'Bahan bangunan dan barang lainnya.' },
];

const VEGETABLES = new Set(['cabbage', 'zucchini', 'cucumber', 'pea', 'green_bean', 'chili_pepper', 'eggplant', 'broccoli', 'cauliflower',
  'radish', 'onion', 'spinach', 'water_spinach']);
const FRUITS = new Set(['watermelon', 'melon', 'kiwi', 'blueberry', 'blackberry', 'raspberry', 'stamina_berry']);
const PLANTS = new Set(['rose', 'hibiscus', 'jasmine', 'sunflower', 'chrysanthemum', 'dahlia', 'marigold', 'tulip', 'orchid', 'lavender',
  'daisy', 'moonflower', 'rice', 'wheat', 'corn', 'soybean', 'sacred_flower', 'grass', 'dry_grass', 'mountain_moss']);
const ANIMAL = new Set(['milk', 'poultry_feed', 'livestock_manure', 'poultry_manure', 'feed_concentrate']);
const FISHING = new Set(['fish_feed', 'lake_snail', 'spire_snail', 'ramshorn_snail', 'sea_shell']);
const SOIL = /fertilizer|booster|^terra_|compost|ash$|^urea$|^calcium$|^phosphate$|^potassium$|^blessing/;

/** "item.apple_fruit_mutation" → "apple_fruit" */
export function baseName(itemId) {
  return String(itemId || '').replace(/^item\./, '').replace(/_mutation$/, '');
}
export const isMutation = (itemId) => /_mutation$/.test(itemId || '');

export function groupOf(item) {
  const base = baseName(item.itemId);
  const cat = String(item.category || '').toLowerCase();
  if (cat === 'tool' || base.startsWith('sprinkler')) return 'alat';
  if (cat === 'seed' || base.endsWith('_seedling') || base === 'seed') return 'benih';
  if (cat === 'fish' || cat === 'bait' || base.startsWith('fishing_') || FISHING.has(base)) return 'ikan';
  if (cat === 'animalproduct' || base.startsWith('animal_') || ANIMAL.has(base)) return 'hewan';
  if (base.endsWith('_fruit') || FRUITS.has(base)) return 'buah';
  if (VEGETABLES.has(base)) return 'sayuran';
  if (PLANTS.has(base)) return 'tumbuhan';
  if (cat === 'food') return 'masakan';
  if (SOIL.test(base)) return 'pupuk';
  return 'bahan';
}

// Item pictures exported from the game by Server/tools/Export-ItemIcons.ps1.
let iconIndex;
export function loadItemIcons() {
  iconIndex ??= fetch('/img/items/index.json').then(r => (r.ok ? r.json() : [])).then(list => new Set(list)).catch(() => new Set());
  return iconIndex;
}
/** Picture URL for an item: the admin's uploaded icon, else the game's own, else null. */
export function itemIconUrl(icons, item) {
  if (item.iconVersion > 0) return `/api/catalog/${encodeURIComponent(item.itemId)}/icon?v=${item.iconVersion}`;
  return icons?.has(item.itemId) ? gameIconUrl(item.itemId) : null;
}
export const gameIconUrl = (itemId) => `/img/items/${encodeURIComponent(String(itemId).replace(/^item\./, ''))}.png`;
