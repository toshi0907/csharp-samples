using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace CSharpSamples.Tests
{
    public class SingleSelectCheckBoxGroupTests
    {
        private CheckBox box1;
        private CheckBox box2;
        private CheckBox box3;

        [SetUp]
        public void SetUp()
        {
            box1 = new CheckBox();
            box2 = new CheckBox();
            box3 = new CheckBox();
        }

        [TearDown]
        public void TearDown()
        {
            box1.Dispose();
            box2.Dispose();
            box3.Dispose();
        }

        [Test]
        public void DefaultConstructor_AllowsNone()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                Assert.IsTrue(group.AllowNone);
            }
        }

        [Test]
        public void Check_UnchecksOthers()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.AddRange(box1, box2, box3);

                box1.Checked = true;
                box2.Checked = true;

                Assert.IsFalse(box1.Checked);
                Assert.IsTrue(box2.Checked);
                Assert.IsFalse(box3.Checked);
                Assert.AreEqual(box2, group.CheckedCheckBox);
            }
        }

        [Test]
        public void Uncheck_WhenAllowNone_LeavesNoneChecked()
        {
            using (var group = new SingleSelectCheckBoxGroup(true))
            {
                group.AddRange(box1, box2);
                box1.Checked = true;

                box1.Checked = false;

                Assert.IsFalse(box1.Checked);
                Assert.IsFalse(box2.Checked);
                Assert.AreEqual(null, group.CheckedCheckBox);
            }
        }

        [Test]
        public void Uncheck_WhenNotAllowNone_KeepsChecked()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            {
                group.AddRange(box1, box2);
                box1.Checked = true;

                box1.Checked = false;

                Assert.IsTrue(box1.Checked);
                Assert.AreEqual(box1, group.CheckedCheckBox);
            }
        }

        [Test]
        public void Uncheck_WhenNotAllowNone_ByUserClick_KeepsChecked()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            using (var clickable = new ClickableCheckBox())
            {
                group.AddRange(box1, clickable);
                clickable.PerformClick();
                Assert.IsTrue(clickable.Checked);

                clickable.PerformClick();

                Assert.IsTrue(clickable.Checked);
                Assert.IsFalse(box1.Checked);
            }
        }

        [Test]
        public void Check_WhenNotAllowNone_SwitchesSelection()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            {
                group.AddRange(box1, box2);
                box1.Checked = true;

                box2.Checked = true;

                Assert.IsFalse(box1.Checked);
                Assert.IsTrue(box2.Checked);
            }
        }

        [Test]
        public void AllowNone_CanBeChanged()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            {
                group.Add(box1);
                box1.Checked = true;

                group.AllowNone = true;
                box1.Checked = false;

                Assert.IsFalse(box1.Checked);
            }
        }

        [Test]
        public void Add_CheckedBox_UnchecksOthers()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                box1.Checked = true;
                box2.Checked = true;

                group.AddRange(box1, box2);

                Assert.IsFalse(box1.Checked);
                Assert.IsTrue(box2.Checked);
            }
        }

        [Test]
        public void Add_Null_Throws()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                Assert.Throws<ArgumentNullException>(() => group.Add(null));
            }
        }

        [Test]
        public void Add_Duplicate_Throws()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.Add(box1);
                Assert.Throws<ArgumentException>(() => group.Add(box1));
            }
        }

        [Test]
        public void AddRange_Null_Throws()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                Assert.Throws<ArgumentNullException>(() => group.AddRange(null));
            }
        }

        [Test]
        public void CheckBoxes_ReturnsRegisteredInOrder()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.AddRange(box2, box1);
                Assert.SequenceEqual(new[] { box2, box1 }, group.CheckBoxes);
                Assert.IsTrue(group.CheckBoxes.IsReadOnly);
            }
        }

        [Test]
        public void Remove_DetachesCheckBox()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.AddRange(box1, box2);

                Assert.IsTrue(group.Remove(box1));
                Assert.IsFalse(group.Contains(box1));

                box2.Checked = true;
                box1.Checked = true;

                Assert.IsTrue(box1.Checked);
                Assert.IsTrue(box2.Checked);
            }
        }

        [Test]
        public void Remove_NotRegistered_ReturnsFalse()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                Assert.IsFalse(group.Remove(box1));
                Assert.IsFalse(group.Remove(null));
            }
        }

        [Test]
        public void Clear_DetachesAll()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.AddRange(box1, box2);
                group.Clear();

                box1.Checked = true;
                box2.Checked = true;

                Assert.IsEmpty(group.CheckBoxes);
                Assert.IsTrue(box1.Checked);
                Assert.IsTrue(box2.Checked);
            }
        }

        [Test]
        public void CheckedCheckBox_Set_ChecksOnlyThat()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.AddRange(box1, box2);
                box1.Checked = true;

                group.CheckedCheckBox = box2;

                Assert.IsFalse(box1.Checked);
                Assert.IsTrue(box2.Checked);
            }
        }

        [Test]
        public void CheckedCheckBox_SetNull_UnchecksAllEvenIfNotAllowNone()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            {
                group.AddRange(box1, box2);
                box1.Checked = true;

                group.CheckedCheckBox = null;

                Assert.IsFalse(box1.Checked);
                Assert.IsFalse(box2.Checked);
            }
        }

        [Test]
        public void CheckedCheckBox_SetNotRegistered_Throws()
        {
            using (var group = new SingleSelectCheckBoxGroup())
            {
                group.Add(box1);
                Assert.Throws<ArgumentException>(() => group.CheckedCheckBox = box2);
            }
        }

        [Test]
        public void CheckedChanged_RaisedOnlyWhenSelectionChanges()
        {
            using (var group = new SingleSelectCheckBoxGroup(false))
            {
                group.AddRange(box1, box2);
                int count = 0;
                group.CheckedChanged += delegate { count++; };

                box1.Checked = true;
                Assert.AreEqual(1, count);

                box2.Checked = true;
                Assert.AreEqual(2, count);

                // 外したチェックが戻されるので、選択は変わらない
                box2.Checked = false;
                Assert.AreEqual(2, count);
            }
        }

        [Test]
        public void Dispose_DetachesAllAndThrowsAfterward()
        {
            var group = new SingleSelectCheckBoxGroup();
            group.AddRange(box1, box2);
            group.Dispose();

            box1.Checked = true;
            box2.Checked = true;

            Assert.IsTrue(box1.Checked);
            Assert.IsTrue(box2.Checked);
            Assert.Throws<ObjectDisposedException>(() => group.Add(box3));
            Assert.DoesNotThrow(() => group.Dispose());
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(SingleSelectCheckBoxGroup));

            using (var group = new RecordingGroup())
            {
                group.AddRange(box1, box2);
                box1.Checked = true;
                box2.Checked = true;

                Assert.AreEqual(2, group.ItemCount);
                Assert.AreEqual(box2, group.FindChecked());
                Assert.SequenceEqual(new[] { box1, box2 }, group.ChangedCheckBoxes);
                Assert.IsFalse(group.Disposed);
            }
        }

        /// <summary>保護メンバーを確認するための派生クラス。</summary>
        private sealed class RecordingGroup : SingleSelectCheckBoxGroup
        {
            public readonly List<CheckBox> ChangedCheckBoxes = new List<CheckBox>();

            public int ItemCount
            {
                get { return Items.Count; }
            }

            public bool Disposed
            {
                get { return IsDisposed; }
            }

            public CheckBox FindChecked()
            {
                return FindCheckedCheckBox();
            }

            protected override void OnCheckBoxCheckedChanged(CheckBox checkBox)
            {
                if (!IsUpdating)
                {
                    ChangedCheckBoxes.Add(checkBox);
                }

                base.OnCheckBoxCheckedChanged(checkBox);
            }
        }

        /// <summary>クリック（ユーザー操作）でチェック状態を切り替えるためのチェックボックス。</summary>
        private sealed class ClickableCheckBox : CheckBox
        {
            public void PerformClick()
            {
                OnClick(EventArgs.Empty);
            }
        }
    }
}
