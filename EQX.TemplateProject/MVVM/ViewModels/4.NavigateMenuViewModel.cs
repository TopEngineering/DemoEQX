using CommunityToolkit.Mvvm.Input;
using EQX.Core.Common;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace EQX.TemplateProject.MVVM.ViewModels
{
    public class NavigateMenuViewModel : ViewModelBase
    {
        #region Command(s)
        public ObservableCollection<NavigationButton> NavigationButtons { get; set; }
        public ICommand NavigateToViewModelCommand => new RelayCommand<Type>(viewModelType =>
        {
            if (viewModelType != null)
                _navigationService.NavigateTo(viewModelType);
        });
        
        public IRelayCommand AutoNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<AutoViewModel>();
                });
            }
        }

        public IRelayCommand ManualNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<ManualViewModel>();
                });
            }
        }

        public IRelayCommand DataNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<DataViewModel>();
                });
            }
        }

        public IRelayCommand TeachNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<TeachViewModel>();
                });
            }
        }

        public IRelayCommand VisionNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<VisionViewModel>();
                });
            }
        }

        public IRelayCommand LogNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<LogViewModel>();
                });
            }
        }

        public IRelayCommand UserNavigate => new RelayCommand(() =>
        {
            _navigationService.NavigateTo<LoginViewModel>();
        });

        public IRelayCommand DevNavigate
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _navigationService.NavigateTo<DevViewModel>();
                });
            }
        }

        public ICommand ApplicationCloseCommand
        {
            get
            {
                return new RelayCommand(() =>
                {
                    _viewModelProvider.Create<HeaderViewModel>().ApplicationCloseCommand.Execute(null);
                });
            }
        }

        public string CurrentUserLabel
        {
            get => _currentUserLabel;
            private set => SetProperty(ref _currentUserLabel, value);
        }
        #endregion

        public NavigateMenuViewModel(INavigationService navigationService,
            UserStore userStore,
            IViewModelFactory viewModelProvider)
        {
            _navigationService = navigationService;
            _userStore = userStore;
            _viewModelProvider = viewModelProvider;

            // TODO: Remove this

            _userStore.UserChanged += _userStore_UserChanged;
            UpdateNavigationButtons();
            UpdateCurrentUserLabel();
        }

        private void UpdateNavigationButtons()
        {
            var buttons = new ObservableCollection<NavigationButton>
            {
                new NavigationButton { Label = "Auto", ViewModelType = typeof(AutoViewModel), ImageKey = "image_auto_selected", DisabledImageKey = "image_auto_normal_dark" },
                new NavigationButton { Label = "Manual", ViewModelType = typeof(ManualViewModel), ImageKey = "image_manual_selected", DisabledImageKey = "image_manual_normal_dark" },
                new NavigationButton { Label = "Data", ViewModelType = typeof(DataViewModel), ImageKey = "image_data_selected", DisabledImageKey = "image_data_normal" }
            };

            if (_userStore.Permission != EPermission.Operator)
            {
                buttons.Add(new NavigationButton { Label = "Teach", ViewModelType = typeof(TeachViewModel), ImageKey = "image_teach_selected", DisabledImageKey = "image_teach_normal" });
            }

            if (_userStore.Permission == EPermission.SuperUser)
            {
                buttons.Add(new NavigationButton { Label = "Dev", ViewModelType = typeof(DevViewModel), ImageKey = "square_auto_seleted", DisabledImageKey = "square_auto_normal" });
            }

            buttons.Add(new NavigationButton { Label = "IO Monitoring", ViewModelType = typeof(IOMonitoringViewModel), ImageKey = "image_IO_selected", DisabledImageKey = "image_IO_normal" });

            buttons.Add(new NavigationButton { Label = "Vision", ViewModelType = typeof(VisionViewModel), ImageKey = "image_camera_selected", DisabledImageKey = "image_camera_normal_light" });
            NavigationButtons = buttons;
            OnPropertyChanged(nameof(NavigationButtons));
        }

        private void UpdateCurrentUserLabel()
        {
            var permissionLabel = _userStore.Permission switch
            {
                EPermission.SuperUser => "SuperUser",
                EPermission.Operator => "Operator",
                _ => "Admin"
            };

            CurrentUserLabel = $"{permissionLabel}";
        }

        private void _userStore_UserChanged()
        {
            UpdateNavigationButtons();
            UpdateCurrentUserLabel();
        }

        public override void Dispose()
        {
            _userStore.UserChanged -= _userStore_UserChanged;
            base.Dispose();
        }

        #region Privates
        private readonly INavigationService _navigationService;
        private readonly UserStore _userStore;
        private readonly IViewModelFactory _viewModelProvider;
        private string _currentUserLabel = string.Empty;
        #endregion
    }
}
