const { SlashCommandBuilder } = require('discord.js');
const { addPlayer, addName, addText, addBool } = require('../core/opts');
const items = require('../core/items');
const { UserError, safeKey, own, prefabName } = require('../game/text');
const { give } = require('./spawn');
const { check } = require('../features/strings');

const MAX_STRINGS = 20;

function carriedOf(inv) {
  const seen = new Set();
  const out = [];
  for (const e of [inv.RightHand, inv.LeftHand, ...(inv.Belt || []), ...(inv.Back || [])]) {
    if (!e || e.Identifier == null || seen.has(Number(e.Identifier))) continue;
    seen.add(Number(e.Identifier));
    out.push(e);
  }
  return out;
}

async function carried(s, who) {
  const inv = await s.inventory(who);
  const list = inv ? carriedOf(inv) : [];
  if (list.length === 0) throw new UserError(`${who} carries nothing in their hands, belt or on their back.`);
  const strings = [];
  const skipped = [];
  for (const e of list.slice(0, MAX_STRINGS)) {
    const item = prefabName(e.Name || '') || 'item';
    const text = await s.entityString(Number(e.Identifier)).catch(() => null);
    let data = null;
    try {
      data = text ? check(text) : null;
    } catch {
      data = null;
    }
    if (data) strings.push({ item, data });
    else skipped.push(item);
  }
  if (strings.length === 0) throw new UserError(`The game gave no save string for what ${who} carries. Hold still and try again.`);
  return { strings, skipped };
}

function contents(kit) {
  const parts = (kit.items || []).map((x) => `${x.count} x ${x.name}`);
  for (const x of kit.strings || []) parts.push(`${x.item} (exact, with what is inside)`);
  return parts.join(', ') || 'nothing';
}

function parse(text) {
  const out = [];
  for (const part of String(text).split(/[,;\n]+/).map((x) => x.trim()).filter(Boolean)) {
    const m = part.match(/^(?:(\d+)\s*x\s*)?(.+?)(?:\s*[x*:]\s*(\d+))?$/i);
    if (!m) throw new UserError(`Cannot read "${part}".`);
    const count = Number(m[1] || m[3] || 1);
    const item = items.resolve(m[2]);
    if (!item) throw new UserError(`No item matches "${m[2]}". Use exact names or prefab hashes.`);
    out.push({ hash: item.hash, name: item.name, count: Math.max(1, Math.min(50, count)) });
  }
  if (out.length === 0) throw new UserError('List at least one item, like "Iron Ingot x5, Wooden Bag".');
  if (out.reduce((n, x) => n + x.count, 0) > 100) throw new UserError('A kit can hold at most 100 items in total.');
  return out;
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('kit')
    .setDescription('Item bundles you can hand out')
    .addSubcommand((s) => addText(addName(s.setName('create').setDescription('Make or replace a kit'), 'name', 'Kit name'), 'items', 'Like: Iron Ingot x5, Wooden Bag, 3 x Stick', { max: 1000 }))
    .addSubcommand((s) => addPlayer(addName(s.setName('save').setDescription('Save what a player carries as a kit: hands, belt and back, bags with what is in them'), 'name', 'Kit name'), { required: false, description: 'Who carries it, default you' }))
    .addSubcommand((s) => addBool(addName(addPlayer(s.setName('give').setDescription('Spawn a kit in front of a player')), 'kit', 'Which kit', { auto: true }), 'mail', 'Send it to their mailbox instead (needs BotCore)', { required: false }))
    .addSubcommand((s) => s.setName('list').setDescription('Every kit'))
    .addSubcommand((s) => addName(addName(s.setName('rename').setDescription('Give a kit a new name'), 'kit', 'Which kit', { auto: true }), 'name', 'New name'))
    .addSubcommand((s) => addName(s.setName('delete').setDescription('Delete a kit'), 'kit', 'Which kit', { auto: true })),
  access: { give: 'owner', '*': 'admin' },

  async run(ctx) {
    const s = ctx.needServer();
    const kits = ctx.data('kits', {});
    if (ctx.sub === 'list') {
      const lines = Object.entries(kits).map(([k, v]) => `**${k}**: ${contents(v)}`);
      return ctx.info('Kits', lines.join('\n') || 'No kits yet. Make one with /kit create.');
    }
    if (ctx.sub === 'create') {
      const key = safeKey(ctx.opt('name'));
      kits[key] = { items: parse(ctx.opt('items')), by: ctx.user.tag, at: Date.now() };
      ctx.save('kits');
      ctx.note(`${key}: ${kits[key].items.map((x) => `${x.count}x${x.hash}`).join(',')}`);
      return ctx.ok('Kit saved', `**${key}**: ${kits[key].items.map((x) => `${x.count} x ${x.name}`).join(', ')}`);
    }
    if (ctx.sub === 'save') {
      ctx.needOnline();
      const key = safeKey(ctx.opt('name'));
      const who = ctx.opt('player') ? ctx.player() : ctx.self();
      const got = await carried(s, who);
      kits[key] = { items: [], strings: got.strings, by: ctx.user.tag, from: who, at: Date.now() };
      ctx.save('kits');
      ctx.note(`${key}: ${got.strings.map((x) => x.item).join(',')} from ${who}`);
      const left = got.skipped.length ? `\nNot saved, the game gave no save string: ${got.skipped.join(', ')}.` : '';
      return ctx.ok('Kit saved', `**${key}**: ${contents(kits[key])}${left}`);
    }
    const key = String(ctx.opt('kit')).toLowerCase();
    const kit = own(kits, key);
    if (!kit) throw new UserError(`There is no kit called "${key}".`);
    if (ctx.sub === 'rename') {
      const to = safeKey(ctx.opt('name'));
      if (to === key) return ctx.ok('Kit renamed', `${key} keeps its name.`);
      if (own(kits, to)) throw new UserError(`There is already a kit called "${to}".`);
      kits[to] = kit;
      delete kits[key];
      ctx.save('kits');
      ctx.note(`${key} to ${to}`);
      return ctx.ok('Kit renamed', `${key} is now called ${to}.`);
    }
    if (ctx.sub === 'delete') {
      delete kits[key];
      ctx.save('kits');
      return ctx.ok('Kit deleted', `${key} is gone.`);
    }
    ctx.needOnline();
    const name = ctx.player();
    const lines = [];
    for (const x of kit.strings || []) {
      if (ctx.opt('mail')) {
        const user = await s.lookup(name);
        await s.run(`trade post-string "${user.username}" ${x.data}`);
      } else {
        await s.run(`spawn string "${name}" ${x.data}`);
      }
      lines.push(`1 x ${x.item}`);
    }
    for (const x of kit.items || []) {
      let made = 0;
      if (ctx.opt('mail')) {
        const user = await s.lookup(name);
        made = (await ctx.bot.economy.deliver(s, user.username, { hash: x.hash }, x.count)).delivered;
      } else {
        const cap = x.count > 1 ? await ctx.bot.economy.stackOf(s, x.hash) : 1;
        made = await give(s, name, items.byHash(x.hash) || { hash: x.hash, name: x.name }, x.count, '', cap);
      }
      lines.push(`${made} x ${x.name}`);
    }
    ctx.note(`${key} to ${name}`);
    return ctx.ok(`Kit ${key} given to ${name}`, lines.join('\n'));
  },
};
