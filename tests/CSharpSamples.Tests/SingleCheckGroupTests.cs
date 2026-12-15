using System;
using System.Windows.Forms;

namespace CSharpSamples.Tests
{
    public class SingleCheckGroupTests
    {
        private ClickableCheckBox first;
        private ClickableCheckBox second;
        private ClickableCheckBox third;

        [SetUp]
        public void SetUp()
        {
            first = new ClickableCheckBox();
            second = new ClickableCheckBox();
            third = new ClickableCheckBox();
        }

        [TearDown]
        public void TearDown()
        {
            first.Dispose();
            second.Dispose();
            third.Dispose();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Click_UnchecksOthers(bool allowNone)
        {
            SingleCheckGroup group = CreateGroup(allowNone);

            first.RaiseClick();
            second.RaiseClick();

            Assert.IsFalse(first.Checked);
            Assert.IsTrue(second.Checked);
            Assert.IsFalse(third.Checked);
            Assert.AreEqual(second, group.CheckedCheckBox);
        }

        [Test]
        public void Uncheck_AllowNone_LeavesNothingChecked()
        {
            SingleCheckGroup group = CreateGroup(true);

            first.RaiseClick();
            first.RaiseClick();

            Assert.IsFalse(first.Checked);
            Assert.AreEqual(null, group.CheckedCheckBox);
        }

        [Test]
        public void Uncheck_NotAllowNone_ChecksAgain()
        {
            SingleCheckGroup group = CreateGroup(false);

            first.RaiseClick();
            first.RaiseClick();

            Assert.IsTrue(first.Checked);
            Assert.AreEqual(first, group.CheckedCheckBox);
        }

        [Test]
        public void AllowNone_CanBeChangedLater()
        {
            SingleCheckGroup group = CreateGroup(true);
            first.Checked = true;

            group.AllowNone = false;
            first.Checked = false;
            Assert.IsTrue(first.Checked);

            group.AllowNone = true;
            first.Checked = false;
            Assert.IsFalse(first.Checked);
        }

        [Test]
        public void DefaultConstructor_AllowsNone()
        {
            Assert.IsTrue(new SingleCheckGroup().AllowNone);
        }

        [Test]
        public void Add_SecondChecked_KeepsFirst()
        {
            first.Checked = true;
            second.Checked = true;

            CreateGroup(false);

            Assert.IsTrue(first.Checked);
            Assert.IsFalse(second.Checked);
        }

        [Test]
        public void Add_NothingChecked_ChecksNothing()
        {
            Assert.AreEqual(null, CreateGroup(false).CheckedCheckBox);
        }

        [Test]
        public void OtherHandlerMovesCheck_LaterCheckWins()
        {
            SingleCheckGroup group = CreateGroup(false);
            first.Checked = true;
            first.CheckedChanged += delegate
            {
                if (!first.Checked)
                {
                    third.Checked = true;
                }
            };

            second.Checked = true;

            Assert.IsFalse(first.Checked);
            Assert.IsFalse(second.Checked);
            Assert.IsTrue(third.Checked);
            Assert.AreEqual(third, group.CheckedCheckBox);
        }

        [Test]
        public void Add_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SingleCheckGroup().Add(null));
            Assert.Throws<ArgumentNullException>(() => new SingleCheckGroup().AddRange((CheckBox[])null));
        }

        [Test]
        public void Add_Twice_Throws()
        {
            SingleCheckGroup group = CreateGroup(true);

            Assert.Throws<ArgumentException>(() => group.Add(first));
        }

        [Test]
        public void Remove_StopsControllingCheckBox()
        {
            SingleCheckGroup group = CreateGroup(false);
            first.Checked = true;

            Assert.IsTrue(group.Remove(first));
            Assert.IsFalse(group.Remove(first));
            second.Checked = true;

            Assert.IsTrue(first.Checked);
            Assert.SequenceEqual(new CheckBox[] { second, third }, group.CheckBoxes);
        }

        [Test]
        public void Clear_RemovesAll()
        {
            SingleCheckGroup group = CreateGroup(false);

            group.Clear();
            first.Checked = true;
            second.Checked = true;

            Assert.IsEmpty(group.CheckBoxes);
            Assert.IsTrue(first.Checked);
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(SingleCheckGroup));

            var group = new CountingCheckGroup();
            group.Add(first);
            first.Checked = true;

            Assert.AreEqual(1, group.ChangedCount);
        }

        private SingleCheckGroup CreateGroup(bool allowNone)
        {
            var group = new SingleCheckGroup(allowNone);
            group.AddRange(first, second, third);
            return group;
        }

        /// <summary>クリック操作をテストから起こすためのクラス。</summary>
        private class ClickableCheckBox : CheckBox
        {
            public void RaiseClick()
            {
                OnClick(EventArgs.Empty);
            }
        }

        /// <summary>継承して処理を差し替えられることを確認するクラス。</summary>
        private class CountingCheckGroup : SingleCheckGroup
        {
            public int ChangedCount { get; private set; }

            protected override void OnCheckBoxCheckedChanged(CheckBox checkBox)
            {
                ChangedCount++;
                base.OnCheckBoxCheckedChanged(checkBox);
            }
        }
    }
}
