const { SlashCommandBuilder } = require('discord.js');
const { addText, addInt, addName, addBool } = require('../core/opts');
const { minutes } = require('../core/ui');

module.exports = {
  data: new SlashCommandBuilder()
    .setName('announce')
    .setDescription('Messages that repeat in game on a timer')
    .addSubcommand((s) => addBool(addInt(addInt(addText(s.setName('add').setDescription('Add a repeating message'), 'text', 'The message'), 'every', 'Minutes between showings', { min: 5, max: 1440 }), 'seconds', 'How long it stays on screen (default 8)', { required: false, min: 3, max: 30 }), 'bell', 'Ring the bell and show a banner (default yes)', { required: false }))
    .addSubcommand((s) => addBool(addInt(addText(s.setName('now').setDescription('Show a message to everyone in game right now'), 'text', 'The message'), 'seconds', 'How long it stays on screen (default 10)', { required: false, min: 3, max: 60 }), 'bell', 'Ring the bell and show a banner (default yes)', { required: false }))
    .addSubcommand((s) => s.setName('list').setDescription('Every repeating message'))
    .addSubcommand((s) => addName(s.setName('remove').setDescription('Delete one'), 'id', 'Its id from /announce list', { max: 8 })),
  access: 'admin',

  async run(ctx) {
    const s = ctx.needServer();
    if (ctx.sub === 'add') {
      const a = ctx.bot.announce.add(s, ctx.opt('text'), ctx.opt('every'), ctx.opt('seconds') || 8, ctx.opt('bell') !== false);
      ctx.note(`${a.id}: ${a.text}`);
      return ctx.ok('Announcement added', `\`${a.id}\` every ${minutes(a.every)}${a.bell ? ', with the bell' : ''}:\n${a.text}`);
    }
    if (ctx.sub === 'now') {
      const r = await ctx.bot.announce.now(s, ctx.opt('text'), ctx.opt('seconds') || 10, ctx.opt('bell') !== false);
      ctx.note(`now: ${ctx.opt('text')}`);
      const how = r && typeof r.shown === 'number' && r.plain ? `Banner and bell for ${r.shown}, the plain message for ${r.plain.length}.` : 'Shown as the plain game message.';
      return ctx.ok('Announced', how);
    }
    if (ctx.sub === 'remove') {
      const ok = ctx.bot.announce.remove(s, String(ctx.opt('id')).toLowerCase());
      return ok ? ctx.ok('Removed', `Announcement ${ctx.opt('id')} is gone.`) : ctx.warn('Not found', `No announcement ${ctx.opt('id')}.`);
    }
    const list = Object.values(ctx.bot.announce.doc(s));
    return ctx.info('Announcements', list.map((a) => `\`${a.id}\` every ${minutes(a.every)}${a.bell === false ? '' : ', bell'}: ${a.text}`).join('\n') || 'None yet.');
  },
};
