import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/data/repositories/loyalty_repository.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_event.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_state.dart';

class ProfileBloc extends Bloc<ProfileEvent, ProfileState> {
  final LoyaltyRepository repository;

  ProfileBloc(this.repository) : super(const ProfileState()) {
    on<ProfileLoadRequested>(_onLoadRequested);
  }

  Future<void> _onLoadRequested(ProfileLoadRequested event, Emitter<ProfileState> emit) async {
    emit(state.copyWith(isLoading: true, clearError: true));

    String? error;
    final data = await repository.loadProfileData(onError: (message) => error = message);

    emit(ProfileState(data: data, isLoading: false, error: data == null ? error : null));
  }
}
