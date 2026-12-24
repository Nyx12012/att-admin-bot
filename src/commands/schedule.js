const { SlashCommandBuilder } = require('discord.js');
const { addText, addInt, addName, addBool } = require('../core/opts');

function when(r) {
  const t = Math.floor(r.at / 1000);
  return `<t:${t}:f> (<t:${t}:R>)${r.daily ? `, every day at ${r.daily}` : ''}${r.reason ? `: ${r.reason}` : ''}`;
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('schedule')
    .setDescription('Restarts on a timer, with a bell and a countdown for players')
    .addSubcommand((s) => addText(addBool(addInt(addName(s.setName('restart').setDescription('Restart the server at a time or after some minutes'), 'at', 'Clock time on the bot PC, HH:MM like 04:30', { required: false, max: 5 }), 'minutes', 'Or: minutes from now', { required: false, min: 1, max: 10080 }), 'daily', 'Every day at that time (default no)', { required: false }), 'reason', 'Shown to players with the warnings', { required: false, max: 80 }))
    .addSubcommand((s) => s.setName('list').setDescription('Every scheduled restart'))
    .addSubcommand((s) => addName(s.setName('cancel').setDescription('Cancel one'), 'id', 'Its id from /schedule list', { max: 8 })),
  access: 'admin',

  async run(ctx) {
    const s = ctx.needServer();
    if (ctx.sub === 'restart') {
      const r = ctx.bot.schedule.add(s, { at: ctx.opt('at'), minutes: ctx.opt('minutes'), daily: ctx.opt('daily') === true, reason: ctx.opt('reason') });
      ctx.note(`${r.id} ${new Date(r.at).toISOString()}${r.daily ? ` daily ${r.daily}` : ''}${r.reason ? `: ${r.reason}` : ''}`);
      return ctx.ok('Restart scheduled', `\`${r.id}\` ${when(r)}\nPlayers hear the bell 5 minutes before and see a countdown for the last minute.`);
    }
    if (ctx.sub === 'cancel') {
      const id = String(ctx.opt('id')).toLowerCase();
      const r = ctx.bot.schedule.remove(s, id);
      if (!r) return ctx.warn('Not found', `No scheduled restart ${id}.`);
      ctx.note(id);
      if (r.warned && s.online && s.roster.size) await s.bell('Restart: The restart is called off', 8).catch(() => null);
      return ctx.ok('Cancelled', `Restart ${id} is off.`);
    }
    const list = ctx.bot.schedule.list(s);
    return ctx.info('Scheduled restarts', list.map((r) => `\`${r.id}\` ${when(r)}`).join('\n') || 'None.');
  },
};
