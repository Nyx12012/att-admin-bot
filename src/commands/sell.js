const { SlashCommandBuilder } = require('discord.js');
const { addItem, addInt, addName, addBool, addMaterial } = require('../core/opts');
const items = require('../core/items');
const materials = require('../core/materials');
const { UserError, own } = require('../game/text');

function goods(s, description = 'What to sell') {
  return addName(s, 'goods', description, { auto: true, max: 60 });
}

function limits(s) {
  s.addRoleOption((o) => o.setName('role').setDescription('Only players with this Discord role can sell it').setRequired(false));
  return addName(s, 'gamerole', 'Or only players with this game role, like hunter', { required: false, max: 40 });
}

function onlyOf(x) {
  return Array.isArray(x.only) ? x.only.map((r) => r && r.name).filter(Boolean).join(' or ') : '';
}

function find(doc, text) {
  const key = String(text).toLowerCase();
  const hit = own(doc.items, key);
  if (hit) return hit;
  return Object.values(doc.items).find((x) => x.name.toLowerCase() === key) || null;
}

function priced(x) {
  const only = onlyOf(x);
  return `**${x.name}**: ${x.price} coins each${x.daily ? `, up to ${x.daily} a day` : ''}${only ? `, ${only} only` : ''}`;
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('sell')
    .setDescription('Sell items you carry to the bot for ATM coins (needs BotCore)')
    .addSubcommand((s) => s.setName('list').setDescription('What the bot buys and for how much'))
    .addSubcommand((s) => addInt(goods(s.setName('item').setDescription('Sell what you hold or carry, you confirm first')), 'amount', 'Most to sell (default all you carry)', { required: false, min: 1 }))
    .addSubcommand((s) => limits(addMaterial(addInt(addInt(addItem(s.setName('add').setDescription('Set what the bot pays for an item, or for one wood or metal of it')), 'price', 'Coins paid per item', { min: 1, max: 10000000 }), 'daily', 'Most one player can sell a day', { required: false, min: 1, max: 10000 }))))
    .addSubcommand((s) => addInt(addInt(goods(s.setName('edit').setDescription('Change the price or daily limit of one item, the rest stays'), 'Item on the sell list'), 'price', 'New coins paid per item', { required: false, min: 1, max: 10000000 }), 'daily', 'New most one player can sell a day, 0 for no limit', { required: false, min: 0, max: 10000 }))
    .addSubcommand((s) => addInt(addInt(s.setName('daily').setDescription('Set the daily limit of every item on the sell list at once'), 'limit', 'Most one player can sell a day, 0 for no limit', { min: 0, max: 10000 }), 'was', 'Only items whose limit is this now, 0 for items with no limit', { required: false, min: 0, max: 10000 }))
    .addSubcommand((s) => goods(s.setName('remove').setDescription('Stop buying an item'), 'Item to stop buying'))
    .addSubcommand((s) => addBool(limits(goods(s.setName('only').setDescription('Buy an item only from a job role, or from everyone again'), 'Item on the sell list')), 'remove', 'Take this role off, or with no role open it to everyone', { required: false }))
    .addSubcommand((s) => addBool(s.setName('pause').setDescription('Pause or resume all buying'), 'on', 'True pauses, false resumes')),
  access: { list: 'everyone', item: 'everyone', '*': 'admin' },
  public: ['list'],

  async autocomplete(ctx, focused) {
    if (!ctx.server || focused.name !== 'goods') return [];
    const q = String(focused.value).toLowerCase();
    const all = ctx.bot.economy.buyback(ctx.server).items;
    const rows = Object.entries(all)
      .filter(([, x]) => x.name.toLowerCase().includes(q))
      .map(([key, x]) => ({ name: `${x.name}: ${x.price} coins${onlyOf(x) ? ` (${onlyOf(x)} only)` : ''}`.slice(0, 100), value: key }));
    if (ctx.sub !== 'item') return rows;
    const everything = 'everything you carry'.includes(q) || 'everything'.startsWith(q) ? [{ name: 'Everything you carry that the bot buys, bags stay', value: 'everything' }] : [];
    const kinds = new Map(Object.values(all).filter((x) => x.material && !own(all, String(x.hash))).map((x) => [x.hash, x.base]));
    const groups = [...kinds].filter(([, base]) => base.toLowerCase().includes(q)).map(([hash, base]) => ({ name: `${base}: any kind, priced by what you carry`, value: `all:${hash}` }));
    return everything.concat(groups, rows).slice(0, 25);
  },

  async run(ctx) {
    const s = ctx.needServer();
    const eco = ctx.bot.economy;
    const doc = eco.buyback(s);
    if (ctx.sub === 'list') {
      const list = Object.values(doc.items);
      const head = doc.paused ? 'Buying is paused right now.\n\n' : '';
      return ctx.info('The bot buys', head + (list.map(priced).join('\n') || 'Nothing yet.'));
    }
    if (ctx.sub === 'add') {
      const item = items.resolve(ctx.opt('item'));
      if (!item || item.unknown) throw new UserError(`No item matches "${ctx.opt('item')}". Pick one from the list.`);
      if (!item.pickup) throw new UserError(`${item.name} cannot be picked up, so nobody could sell it.`);
      const price = ctx.opt('price');
      const material = materials.fromOption(ctx.opt('material'));
      eco.assertNoLoop(s, item.hash, { sell: price, material: material && material.value });
      const key = material ? `${item.hash}:${material.value}` : String(item.hash);
      const limit = eco.limitsOf(ctx);
      const was = own(doc.items, key);
      const daily = ctx.opt('daily') != null ? ctx.opt('daily') : was ? was.daily || null : null;
      doc.items[key] = { hash: item.hash, name: materials.named(item.name, material), base: item.name, material: material ? material.value : null, price, daily };
      if (limit.length) doc.items[key].only = limit;
      else if (was && eco.onlyOf(was).length) doc.items[key].only = eco.onlyOf(was);
      eco.saveBuyback(s);
      ctx.note(`${doc.items[key].name} ${price}`);
      return ctx.ok('Price set', priced(doc.items[key]));
    }
    if (ctx.sub === 'only') {
      const x = find(doc, ctx.opt('goods'));
      if (!x) throw new UserError(`The bot does not buy "${ctx.opt('goods')}".`);
      const list = eco.editOnly(ctx, x);
      eco.saveBuyback(s);
      ctx.note(`${x.name}: ${list.length ? eco.onlyText(x) : 'everyone'}`);
      if (!list.length) return ctx.ok('Open to everyone', `Every player can sell ${x.name} to the bot again.`);
      const linked = list.some((r) => r.k.startsWith('d:')) ? '\nDiscord roles count for players who linked their account with /link.' : '';
      return ctx.ok('Job role item', `${x.name}: ${eco.onlyText(x)}.\nOther players do not see it on the tablet's Sell page, and the bot will not buy it from them.${linked}`);
    }
    if (ctx.sub === 'edit') {
      const x = find(doc, ctx.opt('goods'));
      if (!x) throw new UserError(`The bot does not buy "${ctx.opt('goods')}".`);
      const price = ctx.opt('price');
      const daily = ctx.opt('daily');
      if (price == null && daily == null) throw new UserError('Give a new price, a new daily limit, or both.');
      if (price != null) {
        eco.assertNoLoop(s, x.hash, { sell: price, material: x.material });
        x.price = price;
      }
      if (daily != null) x.daily = daily > 0 ? daily : null;
      eco.saveBuyback(s);
      ctx.note(`${x.name}${price != null ? ` price ${price}` : ''}${daily != null ? ` daily ${daily || 'none'}` : ''}`);
      return ctx.ok('Sell item changed', priced(x));
    }
    if (ctx.sub === 'daily') {
      const limit = ctx.opt('limit');
      const was = ctx.opt('was');
      const list = Object.values(doc.items).filter((x) => was == null || (x.daily || 0) === was);
      if (!list.length) throw new UserError(was == null ? 'The sell list is empty.' : `No item has a daily limit of ${was || 'none'} now.`);
      for (const x of list) x.daily = limit > 0 ? limit : null;
      eco.saveBuyback(s);
      ctx.note(`${list.length} items daily ${limit || 'none'}${was != null ? ` (was ${was || 'none'})` : ''}`);
      const kept = Object.keys(doc.items).length - list.length;
      return ctx.ok('Daily limit set', `${list.length} item(s) now ${limit > 0 ? `sell up to ${limit} a day per player` : 'have no daily limit'}.${kept ? ` ${kept} other item(s) kept their limit.` : ''}`);
    }
    if (ctx.sub === 'remove') {
      const x = find(doc, ctx.opt('goods'));
      if (!x) throw new UserError(`The bot does not buy "${ctx.opt('goods')}".`);
      delete doc.items[x.material ? `${x.hash}:${x.material}` : String(x.hash)];
      eco.saveBuyback(s);
      ctx.note(x.name);
      return ctx.ok('Removed', x.name);
    }
    if (ctx.sub === 'pause') {
      doc.paused = ctx.opt('on');
      eco.saveBuyback(s);
      return ctx.ok('Buying', doc.paused ? 'Paused.' : 'Back on.');
    }
    ctx.requireLink('Link your account with /link first, the bot pays your in-game name.');
    const entries = String(ctx.opt('goods')).trim().toLowerCase() === 'everything' ? 'everything' : eco.saleEntries(doc, ctx.opt('goods'));
    if (!entries.length) throw new UserError(`The bot does not buy "${ctx.opt('goods')}". See /sell list.`);
    const r = await eco.sell(ctx, entries, ctx.opt('amount'));
    if (!r) return null;
    return ctx.ok('Sold', `You sold **${r.what}** for **${r.paid} coins**. Your ATM holds ${r.balance}.`);
  },
};
