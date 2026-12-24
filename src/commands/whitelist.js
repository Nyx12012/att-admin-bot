const { SlashCommandBuilder } = require('discord.js');
const { isSafeName, UserError } = require('../game/text');
const targets = require('../core/targets');

function nameOpt(s, description) {
  return s.addStringOption((o) => o.setName('name').setDescription(description).setRequired(true).setMaxLength(32).setAutocomplete(true));
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('whitelist')
    .setDescription('Only players on the list may join (staff and the server owner always may)')
    .addSubcommand((s) => nameOpt(s.setName('add').setDescription('Let a player join while the whitelist is on'), 'In-game name'))
    .addSubcommand((s) => nameOpt(s.setName('remove').setDescription('Take a player off the whitelist'), 'In-game name'))
    .addSubcommand((s) => s.setName('list').setDescription('Who is on the whitelist, and whether it is on'))
    .addSubcommand((s) => s.setName('on').setDescription('Refuse everyone not on the list when they join'))
    .addSubcommand((s) => s.setName('off').setDescription('Let everyone join again'))
    .addSubcommand((s) => s.setName('pass').setDescription('Game roles that always pass, besides owner and admin').addStringOption((o) => o.setName('roles').setDescription('Like: moderator, vip. none for only owner and admin').setRequired(true).setMaxLength(200))),
  access: 'admin',

  async autocomplete(ctx, focused) {
    if (!ctx.server || focused.name !== 'name') return [];
    const q = String(focused.value).toLowerCase();
    if (ctx.sub === 'remove') return ctx.bot.whitelist.doc(ctx.server).names.filter((n) => n.toLowerCase().includes(q)).slice(0, 25);
    return targets.choices(ctx.bot, ctx.server, focused.value);
  },

  async run(ctx) {
    const s = ctx.needServer();
    const w = ctx.bot.whitelist;
    const d = w.doc(s);
    const where = () => (w.serverSide(s)
      ? 'BotCore.Server refuses them as they join, before they load in.'
      : 'This server does not run BotCore.Server 1.12 yet, so the bot kicks them a few seconds after they join instead.');
    const roles = () => `Game roles ${d.pass.join(', ')} always pass.`;
    if (ctx.sub === 'add' || ctx.sub === 'remove') {
      const name = ctx.name('name');
      if (!isSafeName(name)) throw new UserError('That is not a valid in-game name.');
      if (ctx.sub === 'add') {
        const added = w.add(s, name);
        ctx.note(name);
        const known = s.roster.has(name.toLowerCase());
        const note = known ? '' : `\n\nNobody called "${name}" is online right now. The name has to match the in-game name exactly, so check the spelling.`;
        return ctx.ok('Whitelist', `${added ? `${name} is on the whitelist.` : `${name} was already on the whitelist.`} ${d.names.length} name(s).${d.on ? '' : '\nThe whitelist is off, so everyone may join until you use /whitelist on.'}${note}`);
      }
      const gone = w.remove(s, name);
      if (!gone) throw new UserError(`${name} is not on the whitelist.`);
      ctx.note(name);
      const online = s.roster.has(name.toLowerCase()) && d.on ? ` ${name} is online, so the game sends them out unless a game role of theirs passes.` : '';
      return ctx.ok('Whitelist', `${name} is off the whitelist.${online}`);
    }
    if (ctx.sub === 'pass') {
      const pass = w.setPass(s, ctx.opt('roles'));
      ctx.note(pass.join(','));
      return ctx.ok('Whitelist', `Game roles ${pass.join(', ')} always pass. Owner and admin always do.`);
    }
    if (ctx.sub === 'on' || ctx.sub === 'off') {
      w.setOn(s, ctx.sub === 'on');
      ctx.note(ctx.sub);
      if (ctx.sub === 'off') return ctx.ok('Whitelist off', 'Everyone may join again. The list is kept for next time.');
      const outside = s.players().map((p) => p.username).filter((n) => !w.listed(s, n));
      const stay = outside.length ? `\n\nOnline now and not on the list: ${outside.join(', ')}. The game sends them out unless a game role of theirs passes.` : '';
      const empty = d.names.length ? '' : '\n\nThe list is empty, so only staff can join. Add players with /whitelist add.';
      return ctx.ok('Whitelist on', `Only the ${d.names.length} player(s) on the list may join. ${roles()} ${where()}${empty}${stay}`);
    }
    const live = await w.status(s).catch(() => null);
    const refused = live && live.match(/ refused (\d+)/);
    const lines = [
      `The whitelist is **${d.on ? 'on' : 'off'}**. ${roles()}`,
      d.names.length ? `On the list (${d.names.length}): ${d.names.join(', ')}` : 'Nobody is on the list yet.',
    ];
    if (d.on) lines.push(where());
    if (refused) lines.push(`Refused since the server started: ${refused[1]}.`);
    return ctx.info('Whitelist', lines.join('\n').slice(0, 3900));
  },
};
