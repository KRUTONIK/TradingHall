import 'package:equatable/equatable.dart';
import 'package:retail_loyalty_mobile/domain/models/profile_data.dart';

class ProfileState extends Equatable {
  final ProfileData? data;
  final bool isLoading;
  final String? error;

  const ProfileState({this.data, this.isLoading = false, this.error});

  ProfileState copyWith({
    ProfileData? data,
    bool? isLoading,
    String? error,
    bool clearError = false,
  }) =>
      ProfileState(
        data: data ?? this.data,
        isLoading: isLoading ?? this.isLoading,
        error: clearError ? null : error ?? this.error,
      );

  @override
  List<Object?> get props => [data, isLoading, error];
}
