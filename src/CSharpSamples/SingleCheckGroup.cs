using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Forms;

namespace CSharpSamples
{
    /// <summary>
    /// 登録したチェックボックスのうち、チェックできるものを 1 つだけにします。
    /// </summary>
    public class SingleCheckGroup
    {
        private readonly List<CheckBox> checkBoxes = new List<CheckBox>();
        private bool allowNone;

        /// <summary>
        /// どれもチェックされていない状態を許可するグループを作成します。
        /// </summary>
        public SingleCheckGroup()
            : this(true)
        {
        }

        /// <summary>
        /// グループを作成します。
        /// </summary>
        /// <param name="allowNone">どれもチェックされていない状態を許可する場合は true。</param>
        public SingleCheckGroup(bool allowNone)
        {
            this.allowNone = allowNone;
        }

        /// <summary>
        /// どれもチェックされていない状態を許可するかどうかを取得または設定します。
        /// </summary>
        public virtual bool AllowNone
        {
            get { return allowNone; }
            set { allowNone = value; }
        }

        /// <summary>
        /// 登録されているチェックボックスを登録順で取得します。
        /// </summary>
        public virtual ReadOnlyCollection<CheckBox> CheckBoxes
        {
            get { return new List<CheckBox>(checkBoxes).AsReadOnly(); }
        }

        /// <summary>
        /// チェックされているチェックボックスを取得します（無い場合は null）。
        /// </summary>
        public virtual CheckBox CheckedCheckBox
        {
            get { return checkBoxes.Find(c => c.Checked); }
        }

        /// <summary>
        /// チェックボックスを登録します。
        /// </summary>
        /// <param name="checkBox">登録するチェックボックス。</param>
        public virtual void Add(CheckBox checkBox)
        {
            Guard.NotNull(checkBox, "checkBox");
            if (checkBoxes.Contains(checkBox))
            {
                throw new ArgumentException("このチェックボックスはすでに登録されています。", "checkBox");
            }

            // 先に登録されたチェックを優先し、追加する側のチェックを外す
            if (checkBox.Checked && CheckedCheckBox != null)
            {
                checkBox.Checked = false;
            }

            checkBoxes.Add(checkBox);
            checkBox.CheckedChanged += HandleCheckedChanged;
        }

        /// <summary>
        /// 複数のチェックボックスを順に登録します。
        /// </summary>
        /// <param name="items">登録するチェックボックス。</param>
        public virtual void AddRange(params CheckBox[] items)
        {
            Guard.NotNull(items, "items");
            foreach (CheckBox item in items)
            {
                Add(item);
            }
        }

        /// <summary>
        /// チェックボックスの登録を解除します。
        /// </summary>
        /// <param name="checkBox">解除するチェックボックス。</param>
        /// <returns>解除した場合は true、登録されていない場合は false。</returns>
        public virtual bool Remove(CheckBox checkBox)
        {
            if (!checkBoxes.Remove(checkBox))
            {
                return false;
            }

            checkBox.CheckedChanged -= HandleCheckedChanged;
            return true;
        }

        /// <summary>
        /// すべてのチェックボックスの登録を解除します。
        /// </summary>
        public virtual void Clear()
        {
            foreach (CheckBox checkBox in CheckBoxes)
            {
                Remove(checkBox);
            }
        }

        /// <summary>
        /// 登録されたチェックボックスのチェックが変わったときの処理を行います。
        /// </summary>
        /// <param name="checkBox">チェックが変わったチェックボックス。</param>
        protected virtual void OnCheckBoxCheckedChanged(CheckBox checkBox)
        {
            Guard.NotNull(checkBox, "checkBox");
            if (!checkBox.Checked)
            {
                // 他にチェックがある場合は、このグループが外したものなので戻さない
                if (!AllowNone && CheckedCheckBox == null)
                {
                    checkBox.Checked = true;
                }

                return;
            }

            foreach (CheckBox other in CheckBoxes)
            {
                // 他のイベント ハンドラーがチェックを移した場合は、移した先を優先して打ち切る
                if (!checkBox.Checked)
                {
                    return;
                }

                if (other != checkBox)
                {
                    other.Checked = false;
                }
            }
        }

        private void HandleCheckedChanged(object sender, EventArgs e)
        {
            OnCheckBoxCheckedChanged((CheckBox)sender);
        }
    }
}
