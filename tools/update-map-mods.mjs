// Aktualisiert map_mods.json und map_mods_optimization.json mit den aktuellen PoE1-Daten von poe.re.
//
// Aufruf (im Repo-Ordner):  node tools/update-map-mods.mjs
//
// poe.re berechnet fuer jede Map-Mod einen eindeutigen Regex-Tag (trifft keine andere Mod) und eine Tabelle
// mit kuerzeren gemeinsamen Tags fuer Kombinationen von Mods. Beides wird hier uebernommen, damit der
// Regex des Plugins exakt so gebaut werden kann wie bei poe.re.

import { writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const base = "https://data.poe.re";

async function getJson(url, opts) {
  const res = await fetch(url, opts);
  if (!res.ok) throw new Error(`${url}: ${res.status} ${res.statusText}`);
  return res.json();
}

const { current } = await getJson(`${base}/current.json`, { cache: "no-cache" });
const game = current.poe1;
if (!game) throw new Error("current.json enthaelt keinen poe1-Eintrag");

const url = `${base}/generated/poe1/${game.patch}/mapmods/Generated.Map.ENGLISH.min.json?v=${game.commit}`;
const data = await getJson(url);
console.log(`Patch ${game.patch} (${game.commit}): ${data.tokens.length} Map-Mods`);

// Sortierung wie bei poe.re: nach Gefahrenstufe ("scary") absteigend, Nightmare-Mods (Stufe 1001) stehen dadurch oben.
// Bei Gleichstand bleibt die Reihenfolge der poe.re-Daten erhalten (Array.sort ist stabil).
const mods = [...data.tokens]
  .sort((a, b) => b.options.scary - a.options.scary)
  .map((t) => ({
    Name: t.rawText.replaceAll("|", " · "), // mehrzeilige Mods: wie bisher mit " · " getrennt (Presets speichern Mods per Name)
    RegexTag: t.regex,
    IsNightmare: t.options.nm === true,
    Id: t.id,
    Selected: false,
  }));

const lines = mods.map((m) => "  " + JSON.stringify(m));
writeFileSync(join(root, "map_mods.json"), "[\n" + lines.join(",\n") + "\n]\n", "utf8");

const table = Object.fromEntries(
  Object.entries(data.optimizationTable).map(([key, e]) => [key, { Ids: e.ids, Regex: e.regex }])
);
writeFileSync(
  join(root, "map_mods_optimization.json"),
  JSON.stringify(table, null, 1) + "\n",
  "utf8"
);
console.log(`map_mods.json und map_mods_optimization.json (${Object.keys(table).length} Kombinationen) geschrieben.`);
