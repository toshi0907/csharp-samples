using System;
using System.Windows.Forms;

namespace HelloForms
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }

        private void greetButton_Click(object sender, EventArgs e)
        {
            resultLabel.Text = Greeter.Greet(nameTextBox.Text);
        }
    }
}
