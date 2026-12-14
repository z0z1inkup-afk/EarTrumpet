using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace EarTrumpet.UI.ViewModels
{
    class SettingsViewModel : BindableBase, ISettingsViewModel
    {
        public string Title { get; }
        public ObservableCollection<SettingsPageViewModel> Pages { get; }

        private SettingsDialogViewModel _dialog;
        public SettingsDialogViewModel Dialog
        {
            get => _dialog;
            set
            {
                if (_dialog != value)
                {
                    _dialog = value;
                    RaisePropertyChanged(nameof(Dialog));
                }
            }
        }

        private SettingsPageViewModel _selectedPage;
        public SettingsPageViewModel SelectedPage
        {
            get => _selectedPage;
            set
            {
                if (_selectedPage != value)
                {
                    if (_selectedPage != null &&
                        !_selectedPage.NavigatingFrom(new NavigationCookie(() => SelectPageImpl(value))))
                    {
                        RaisePropertyChanged(nameof(SelectedPage));
                        return;
                    }

                    SelectPageImpl(value);
                }
            }
        }

        private WindowViewState _state;

        public SettingsViewModel(string title, IEnumerable<SettingsPageViewModel> pages)
        {
            Title = title;
            Pages = new ObservableCollection<SettingsPageViewModel>(pages ?? Enumerable.Empty<SettingsPageViewModel>());
            if (Pages.Count > 0)
            {
                SelectPageImpl(Pages[0]);
            }
        }

        private void SelectPageImpl(SettingsPageViewModel page)
        {
            if (_selectedPage != null)
            {
                _selectedPage.IsSelected = false;
            }

            _selectedPage = page;
            RaisePropertyChanged(nameof(SelectedPage));

            if (_selectedPage != null)
            {
                _selectedPage.IsSelected = true;
                _selectedPage.NavigatedTo();
            }
        }

        public void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            switch (_state)
            {
                case WindowViewState.Open:
                    if (_selectedPage != null &&
                        !_selectedPage.NavigatingFrom(new NavigationCookie(() => Window.GetWindow((DependencyObject)sender)?.Close())))
                    {
                        e.Cancel = true;
                        return;
                    }

                    _state = WindowViewState.Closing;
                    e.Cancel = true;
                    WindowAnimationLibrary.BeginWindowExitAnimation((Window)sender, () =>
                    {
                        _state = WindowViewState.CloseReady;
                        Window.GetWindow((DependencyObject)sender)?.Close();
                    });
                    break;
                case WindowViewState.Closing:
                    e.Cancel = true;
                    break;
                case WindowViewState.CloseReady:
                    foreach (var page in Pages)
                    {
                        (page as IDisposable)?.Dispose();
                    }
                    break;
            }
        }

        public void ShowDialog(string title, string description, string btn1, string btn2, Action btn1Clicked, Action btn2Clicked)
        {
            Dialog = new SettingsDialogViewModel
            {
                Title = title,
                Description = description,
                Button1Text = btn1,
                Button2Text = btn2,
                Button1Command = new RelayCommand(() =>
                {
                    Dialog = null;
                    btn1Clicked?.Invoke();
                }),
                Button2Command = new RelayCommand(() =>
                {
                    Dialog = null;
                    btn2Clicked?.Invoke();
                })
            };
        }

        public void CompleteNavigation(NavigationCookie cookie)
        {
            cookie.Execute();
        }
    }
}
