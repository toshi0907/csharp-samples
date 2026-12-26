// バージョン: 2.0.1（変更点は doc/src/SingleSelectCheckBoxGroup/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// 登録した複数の <see cref="CheckBox"/> のうち 1 つだけをチェックできるようにするクラスです。
    /// </summary>
    public class SingleSelectCheckBoxGroup : IDisposable
    {
        private readonly List<CheckBox> checkBoxes = new List<CheckBox>();
        private bool allowNone;
        private CheckBox checkedCheckBox;
        private bool updating;
        private bool disposed;

        /// <summary>
        /// 1 つもチェックされない状態を許容するグループを作成します。
        /// </summary>
        public SingleSelectCheckBoxGroup()
            : this(true)
        {
        }

        /// <summary>
        /// 1 つもチェックされない状態を許容するかどうかを指定してグループを作成します。
        /// </summary>
        /// <param name="allowNone">チェックを外して 1 つもチェックされない状態を許容する場合は true。</param>
        public SingleSelectCheckBoxGroup(bool allowNone)
        {
            this.allowNone = allowNone;
        }

        /// <summary>
        /// チェックされているチェックボックスが変わったときに発生します。
        /// </summary>
        public virtual event EventHandler CheckedChanged;

        /// <summary>
        /// チェックを外して 1 つもチェックされない状態を許容するかどうかを取得または設定します。
        /// </summary>
        public virtual bool AllowNone
        {
            get { return allowNone; }
            set { allowNone = value; }
        }

        /// <summary>
        /// 登録されているチェックボックスを登録順に取得します。
        /// </summary>
        public virtual IList<CheckBox> CheckBoxes
        {
            get
            {
                ThrowIfDisposed();
                return new ReadOnlyCollection<CheckBox>(checkBoxes);
            }
        }

        /// <summary>
        /// チェックされているチェックボックスを取得または設定します（無い場合は null）。
        /// </summary>
        public virtual CheckBox CheckedCheckBox
        {
            get
            {
                ThrowIfDisposed();
                return FindCheckedCheckBox();
            }

            set
            {
                ThrowIfDisposed();
                if (value != null && !checkBoxes.Contains(value))
                {
                    throw new ArgumentException("登録されていないチェックボックスです。", "value");
                }

                SetCheckedCheckBox(value);
            }
        }

        /// <summary>
        /// 破棄済みかどうかを返します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// 登録されているチェックボックスの一覧を取得します。
        /// </summary>
        protected List<CheckBox> Items
        {
            get { return checkBoxes; }
        }

        /// <summary>
        /// グループの処理でチェック状態を変更している最中かどうかを取得します。
        /// </summary>
        protected bool IsUpdating
        {
            get { return updating; }
        }

        /// <summary>
        /// チェックボックスを登録します。
        /// </summary>
        /// <param name="checkBox">登録するチェックボックス。</param>
        public virtual void Add(CheckBox checkBox)
        {
            ThrowIfDisposed();
            if (checkBox == null)
            {
                throw new ArgumentNullException("checkBox");
            }

            if (checkBoxes.Contains(checkBox))
            {
                throw new ArgumentException("既に登録されているチェックボックスです。", "checkBox");
            }

            checkBoxes.Add(checkBox);
            checkBox.CheckedChanged += CheckBox_CheckedChanged;

            if (checkBox.Checked)
            {
                // 後から登録したチェックボックスのチェックを優先する
                UncheckOthers(checkBox);
            }

            UpdateCheckedCheckBox();
        }

        /// <summary>
        /// 複数のチェックボックスを順に登録します。
        /// </summary>
        /// <param name="checkBoxes">登録するチェックボックス。</param>
        public virtual void AddRange(params CheckBox[] checkBoxes)
        {
            ThrowIfDisposed();
            if (checkBoxes == null)
            {
                throw new ArgumentNullException("checkBoxes");
            }

            foreach (CheckBox checkBox in checkBoxes)
            {
                Add(checkBox);
            }
        }

        /// <summary>
        /// チェックボックスの登録を解除します。
        /// </summary>
        /// <param name="checkBox">登録を解除するチェックボックス。</param>
        /// <returns>登録を解除した場合は true、登録されていなかった場合は false。</returns>
        public virtual bool Remove(CheckBox checkBox)
        {
            ThrowIfDisposed();
            if (checkBox == null || !checkBoxes.Remove(checkBox))
            {
                return false;
            }

            checkBox.CheckedChanged -= CheckBox_CheckedChanged;
            UpdateCheckedCheckBox();
            return true;
        }

        /// <summary>
        /// すべてのチェックボックスの登録を解除します。
        /// </summary>
        public virtual void Clear()
        {
            ThrowIfDisposed();
            DetachAll();
            UpdateCheckedCheckBox();
        }

        /// <summary>
        /// チェックボックスが登録されているかどうかを返します。
        /// </summary>
        /// <param name="checkBox">確認するチェックボックス。</param>
        /// <returns>登録されている場合は true。</returns>
        public virtual bool Contains(CheckBox checkBox)
        {
            ThrowIfDisposed();
            return checkBox != null && checkBoxes.Contains(checkBox);
        }

        /// <summary>
        /// すべてのチェックボックスの登録を解除します。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// すべてのチェックボックスの登録を解除します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true、ファイナライザーから呼ばれた場合は false。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (disposing)
            {
                DetachAll();
                checkedCheckBox = null;
            }
        }

        /// <summary>
        /// 登録されているチェックボックスのチェック状態が変わったときの処理を行います。
        /// </summary>
        /// <param name="checkBox">チェック状態が変わったチェックボックス。</param>
        protected virtual void OnCheckBoxCheckedChanged(CheckBox checkBox)
        {
            if (updating)
            {
                return;
            }

            if (checkBox.Checked)
            {
                UncheckOthers(checkBox);
            }
            else if (!AllowNone && FindCheckedCheckBox() == null)
            {
                // 1 つもチェックされない状態を許容しないため、外されたチェックを戻す
                updating = true;
                try
                {
                    checkBox.Checked = true;
                }
                finally
                {
                    updating = false;
                }
            }

            UpdateCheckedCheckBox();
        }

        /// <summary>
        /// 指定したチェックボックスだけをチェックし、null の場合はすべてのチェックを外します。
        /// </summary>
        /// <param name="checkBox">チェックするチェックボックス、または null。</param>
        protected virtual void SetCheckedCheckBox(CheckBox checkBox)
        {
            updating = true;
            try
            {
                foreach (CheckBox item in checkBoxes)
                {
                    bool check = item == checkBox;
                    if (item.Checked != check)
                    {
                        item.Checked = check;
                    }
                }
            }
            finally
            {
                updating = false;
            }

            UpdateCheckedCheckBox();
        }

        /// <summary>
        /// 指定したチェックボックス以外のチェックを外します。
        /// </summary>
        /// <param name="checkBox">チェックを残すチェックボックス。</param>
        protected virtual void UncheckOthers(CheckBox checkBox)
        {
            updating = true;
            try
            {
                foreach (CheckBox item in checkBoxes)
                {
                    if (item != checkBox && item.Checked)
                    {
                        item.Checked = false;
                    }
                }
            }
            finally
            {
                updating = false;
            }
        }

        /// <summary>
        /// 登録順で最初にチェックされているチェックボックスを返します（無い場合は null）。
        /// </summary>
        /// <returns>チェックされているチェックボックス、または null。</returns>
        protected virtual CheckBox FindCheckedCheckBox()
        {
            foreach (CheckBox item in checkBoxes)
            {
                if (item.Checked)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>
        /// <see cref="CheckedChanged"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnCheckedChanged(EventArgs e)
        {
            EventHandler handler = CheckedChanged;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// 破棄済みの場合に例外を投げます。
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        private void UpdateCheckedCheckBox()
        {
            CheckBox current = FindCheckedCheckBox();
            if (current != checkedCheckBox)
            {
                checkedCheckBox = current;
                OnCheckedChanged(EventArgs.Empty);
            }
        }

        private void DetachAll()
        {
            foreach (CheckBox item in checkBoxes)
            {
                item.CheckedChanged -= CheckBox_CheckedChanged;
            }

            checkBoxes.Clear();
        }

        private void CheckBox_CheckedChanged(object sender, EventArgs e)
        {
            OnCheckBoxCheckedChanged((CheckBox)sender);
        }
    }
}
