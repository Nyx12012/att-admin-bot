const { SlashCommandBuilder } = require('discord.js');
const { addChoice, addBool } = require('../core/opts');
const Plots = require('../features/plots');

module.exports = {
  data: new SlashCommandBuilder()
    .setName('plotrights')
    .setDescription('What regular plot owners may change about their own plot')
    .addSubcommand((s) => s.setName('show').setDescription('What plot owners may change on this server'))
    .addSubcommand((s) => addBool(addChoice(s.setName('set').setDescription('Let plot owners change one thing, or stop them'), 'what', 'What', [
      ...Plots.RIGHTS.map((r) => ({ name: r.label, value: r.key })),
      { name: 'Everything above', value: 'all' },
    ]), 'on', 'On lets owners change it, off leaves it to admins')),
  access: { show: 'everyone', '*': 'admin' },

  async run(ctx) {
    const s = ctx.needServer();
    const plots = ctx.bot.plots;
    const st = plots.settings(s);
    if (ctx.sub === 'set') {
      const what = ctx.opt('what');
      const on = ctx.opt('on') === true;
      const keys = what === 'all' ? Plots.RIGHTS.map((r) => r.key) : [what];
      for (const k of keys) if (Plots.right(k)) st.rights[k] = on;
      plots.saveSettings(s);
      ctx.note(`${keys.join(',')} ${on ? 'on' : 'off'}`);
    }
    return ctx.ok('What plot owners may change', `${plots.rightsText(s)}\n\nAdmins and staff can always change everything. Turn one on or off with /plotrights set.`);
  },
};
